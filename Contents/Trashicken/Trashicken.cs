using Microsoft.Xna.Framework;
using System;
using System.IO;
using Terraria.GameContent.Bestiary;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 会吃垃圾的小动物。
/// <para>形态是世界状态，见 <see cref="TrashickenWorld"/>，对所有垃鸡生效。</para>
/// <para>移动在所有端运行同一份确定性逻辑，避免客户端靠旧速度外推再被同步拽回；
/// 决策（选目标、吃、分裂、随机转向/起跳）只在服务器/单人端做，结果经 <see cref="SendExtraAI"/> / <see cref="ReceiveExtraAI"/> 同步。</para>
/// <para>行为拆在 Trashicken.*.cs（partial）：Peaceful 找垃圾、Movement 移动、Split 分裂、Hunter 追击、Kamikaze 自爆、Animation 动画。</para>
/// </summary>
public partial class Trashicken : ModNPC
{
    // ========== 同步状态 ==========
    /// <summary>飞行模式：无重力、无视图格碰撞。</summary>
    private bool _flying;

    /// <summary>Hunter 形态下正在追击敌怪。</summary>
    private bool _attacking;

    /// <summary>上一帧见到的世界形态，用来发现形态切换。</summary>
    private TrashickenForm _lastForm = TrashickenForm.Peaceful;

    /// <summary>有决策权的一端：服务器或单人端。</summary>
    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    // ========== 定义 ==========
    public const int TotalFrames = 11;
    private const int MaxNaturalCount = 4;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = TotalFrames;
        Main.npcCatchable[Type] = true;
        NPCID.Sets.CountsAsCritter[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 36;
        NPC.height = 36;
        NPC.lifeMax = 5;
        NPC.damage = 0;
        NPC.defense = 10;
        NPC.knockBackResist = 0.5f;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = 0f;
        NPC.friendly = true;
        NPC.catchItem = (short)ModContent.ItemType<TrashickenItem>();
        // 小动物不该按 1 个名额算，否则几只垃鸡就把刷怪名额吃掉了
        NPC.npcSlots = .3f;
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        => bestiaryEntry.Info.AddRange([BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface, new FlavorTextBestiaryInfoElement("Mods.MatterRecord.Bestiary.Trashicken")]);

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (!spawnInfo.Player.ZoneOverworldHeight || spawnInfo.PlayerInTown || NPC.CountNPCS(Type) >= MaxNaturalCount)
            return 0f;

        return 0.04f;
    }

    // ========== 同步 ==========
    public override void SendExtraAI(BinaryWriter writer)
    {
        BitsByte flags = new();
        flags[0] = _flying;
        flags[1] = _attacking;
        flags[2] = _idle;
        writer.Write((byte)flags);
        writer.Write((short)_targetItem);
        writer.Write((short)_targetEnemy);
        writer.Write((sbyte)_wanderDirection);
        // 原版 SyncNPC 不发送 lifeMax；并且 life == lifeMax 时连 life 都不发。
        // lifeMax 会随吃垃圾增长，必须自己补上两者，否则客户端显示的上限永远是初始的 5。
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        BitsByte flags = reader.ReadByte();
        _flying = flags[0];
        _attacking = flags[1];
        _idle = flags[2];
        _targetItem = reader.ReadInt16();
        _targetEnemy = reader.ReadInt16();
        _wanderDirection = reader.ReadSByte();
        NPC.lifeMax = reader.ReadInt32();
        NPC.life = reader.ReadInt32();
        ApplyFlying();
    }

    /// <summary>飞行状态对应的物理开关。无重力/无碰撞原版不会同步，所以两端每帧都按同一份状态应用。</summary>
    private void ApplyFlying()
    {
        NPC.noGravity = _flying;
        NPC.noTileCollide = _flying;
    }

    /// <summary>切换飞行模式（仅决策端），状态变化时触发同步。嵌在图格里时不退出飞行，否则会被碰撞推挤陷进地里。</summary>
    private void SetFlying(bool flying)
    {
        if (!Authority || _flying == flying)
            return;

        if (!flying && Collision.SolidCollision(NPC.position, NPC.width, NPC.height))
            return;

        _flying = flying;
        ApplyFlying();
        NPC.netUpdate = true;
    }

    // ========== 刷新控制 ==========
    /// <summary>离所有玩家都超过这个距离就允许被刷掉，避免长期占着 NPC 名额。</summary>
    private const float DespawnDistance = 2000f;

    /// <summary>附近没有玩家时催促原版把它刷掉（0.5 秒后消失），防止跑远后还挂在世界里。</summary>
    private void TryDespawnAwayFromPlayers()
    {
        if (!Authority)
            return;

        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.ghost)
                continue;

            if (Vector2.DistanceSquared(player.Center, NPC.Center) < DespawnDistance * DespawnDistance)
                return;
        }

        NPC.EncourageDespawn(30);
    }

    // ========== AI 入口 ==========
    public override bool PreAI()
    {
        // 孵化弹跳中：只做重力 + 落地反弹，跳过形态/飞行/AI
        if (UpdateSpawning())
            return false;

        TrashickenForm form = TrashickenWorld.EffectiveForm;

        // 形态切换要先于 ApplyFlying：大垃鸡消失（Kamikaze→Peaceful/Hunter）时，
        // 还在飞行追玩家的小垃鸡要立刻落地。形态切换各端同步发生（EffectiveForm 基于
        // BigActive，各端用 NPC.AnyNPCs 自算），所以所有端同时清 _flying，不用等同步包。
        if (form != _lastForm)
        {
            _lastForm = form;
            if (form != TrashickenForm.Kamikaze && _flying)
                _flying = false;
            if (Authority)
            {
                ResetTargets();
                NPC.netUpdate = true;
            }
        }

        // 只有自爆形态是敌对的；两端都按世界形态算，不依赖同步包
        NPC.friendly = form != TrashickenForm.Kamikaze;
        ApplyFlying();

        return true;
    }

    public override void AI()
    {
        // 不在进化时清掉音效标记，避免 NPC 实例复用后漏放
        if (!Evolving)
            _evolveSoundPlayed = false;

        // 进化动画期间冻住：不跑形态逻辑、不做决策，只播动画
        if (Evolving)
        {
            UpdateEvolution();
            return;
        }

        TryDespawnAwayFromPlayers();

        if (Authority)
            TickTimers();

        switch (TrashickenWorld.EffectiveForm)
        {
            case TrashickenForm.Kamikaze:
                UpdateKamikaze();
                break;
            case TrashickenForm.Hunter:
                UpdateHunter();
                break;
            default:
                UpdatePeaceful();
                break;
        }

        if (Math.Abs(NPC.velocity.X) > 0.1f)
            NPC.direction = NPC.velocity.X > 0f ? 1 : -1;

        // 自动上一格台阶，和原版地面 NPC 一致（飞行时不需要）
        if (!NPC.noGravity)
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
    }
}
