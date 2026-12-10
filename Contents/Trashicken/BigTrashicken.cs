using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.Localization;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 大垃鸡：垃鸡生命超过 <see cref="Trashicken.BigThreshold"/> 后转化而来。贴图复用垃鸡并放大。
/// <para>每损失 5% 最大生命生成一只垃鸡；附近有垃圾时会先去吃，吸收回复 5% 生命，溢出部分每 50 点再生成一只。</para>
/// <para>平时不追人也没有碰撞伤害，只在附近闲逛、吃垃圾；二阶段（生命低于一半）玩家进入 <see cref="LaserTriggerRange"/> 后朝玩家发射激光（<see cref="BigTrashickenLaser"/>），持续 5 秒。</para>
/// <para>移动在各端同算；吃、生成、激光起停这类决策只在服务器/单人端，状态经 NPC.ai[0] / ai[1] / ai[2] 同步。</para>
/// </summary>
[AutoloadBossHead] // 自动注册 ClassName_Head_Boss 贴图作为 Boss 头像（Boss Checklist / 地图 / 图鉴都用它）
public class BigTrashicken : ModNPC
{
    public const float DrawScale = 4f;
    private const int BaseSize = 36;

    /// <summary>Boss 头像贴图：本体贴图指向的是小垃鸡，头像单独一张。</summary>
    public override string BossHeadTexture => "MatterRecord/Contents/Trashicken/BigTrashicken_Head_Boss";

    /// <summary>贴图每帧底部有 4 行透明留白，放大后要往下补这么多像素，脚才踩在地上。</summary>
    private const int FeetPadding = 4;

    // TrashickenFight 贴图（36x72，两帧各 36x36）上的发射点标记（#66ccff 色块）：
    //   钩爪腹部出口 = frame0 色块左上角像素 (9,24)，4x4 色块中心 = (9+1.5, 24+1.5) = (10.5, 25.5)
    //   激光嘴尖    = frame1 色块左上角像素 (0,13)，2x2 色块中心 = (0+0.5, 13+0.5) = (0.5, 13.5)
    // 单帧 36x36，origin=(18,36)帧底中心对齐到 NPC.Bottom+(0,gfxOffY+FeetPadding*DrawScale)
    // 推导：world = NPC.Bottom + (-face*(px-18)*DrawScale, gfxOffY+FeetPadding*DrawScale+(py-36)*DrawScale)
    private const float FrameHalfWidth = 18f;   // 单帧宽 36 的一半
    private const float FrameFullHeight = 36f;  // 单帧高 36
    private const float HookMarkX = 10.5f;      // 4x4 色块中心 X
    private const float HookMarkY = 25.5f;      // 4x4 色块中心 Y
    private const float LaserMarkX = 0.5f;      // 2x2 色块中心 X
    private const float LaserMarkY = 13.5f;     // 2x2 色块中心 Y

    // 状态码故意从 1 开始：原版同步只在 ai 值非 0 时写入，用 0 做状态会导致回到空闲时不同步。
    public const int StateWander = 1;
    public const int StateEat = 2;
    public const int StateLaser = 3;

    private const float EatDistance = 70f;
    private const float HookRange = 350f;          // 垃圾进这个范围就站定射钩爪
    private const int HookCooldownTime = 30;
    private const int EatGiveUpTime = 180;         // 追垃圾没有进展多久就放弃
    private const int IgnoreTime = 300;            // 放弃后忽略该垃圾多久
    public const int LaserChargeTime = 60;         // 1 秒蓄力，配合嘴部星芒给玩家反应时间
    private const int LaserDuration = 300;         // 5 秒激光
    private const int LaserCooldownTime = 600;
    private const float LaserTriggerRange = 900f;
    private const int OverflowPerSpawn = 50;
    // 原版 hostile 弹幕击中玩家时伤害 = damage × EnemyDamageMultiplier × 2（经典×2 / 专家×4 / 大师×6）。
    // 设 damage=10 → 玩家实际受伤 20/40/60（经典/专家/大师），原版按难度自动缩放。
    private const int LaserDamage = 10;

    // 闲逛参数
    private const float WanderSpeed = 2f;         // 闲逛最大移速（远低于吃垃圾时的 2.2）
    private const int WanderMinTime = 120;         // 每步闲逛最短/最长持续帧数
    private const int WanderMaxTime = 360;
    private const float WanderIdleChance = 0.3f;   // 换向时停下来发呆的概率

    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;

    private int _animFrame;
    private int _laserTimer;
    private int _laserCooldown;
    private int _lastLife = -1;
    private int _damageAccum;
    private int _overflowAccum;
    private int _eatTimer;
    private int _ignoredItem = -1;
    private int _ignoreTimer;
    private int _hookCooldown;
    private int _wanderTimer;

    private int State
    {
        get => (int)NPC.ai[0];
        set
        {
            if ((int)NPC.ai[0] == value) return;
            NPC.ai[0] = value;
            NPC.netUpdate = true;
        }
    }

    /// <summary>垃圾物品索引，-1 表示没有。存进 ai[1] 时 +1，0 留给“无”。</summary>
    private int GarbageTarget
    {
        get => (int)NPC.ai[1] - 1;
        set
        {
            if (GarbageTarget == value) return;
            NPC.ai[1] = value + 1;
            NPC.netUpdate = true;
        }
    }

    /// <summary>激光状态已经持续了多少帧，激光弹幕靠它判断蓄力/开火。</summary>
    public int LaserTimer => _laserTimer;

    /// <summary>闲逛方向：-1 左 / 0 发呆 / 1 右。存 ai[2] 时 +1，0 值不同步的老问题同状态码。</summary>
    private int WanderDir
    {
        get => (int)NPC.ai[2] - 1;
        set
        {
            if (WanderDir == value) return;
            NPC.ai[2] = value + 1;
            NPC.netUpdate = true;
        }
    }

    /// <summary>当前要吃的垃圾物品索引，-1 表示没有。钩爪每帧直接读它。</summary>
    public int TargetItem => GarbageTarget;


    // 贴图直接用垃鸡的
    public override string Texture => "MatterRecord/Contents/Trashicken/Trashicken";

    // 站立特写贴图：frame 0 = 吃垃圾（腹部黑开口，钩爪出口），frame 1 = 激光（张嘴）
    private Asset<Texture2D> _fightAsset;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Trashicken.TotalFrames;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.BossBestiaryPriority.Add(Type);
        NPCID.Sets.DebuffImmunitySets.Add(Type, new NPCDebuffImmunityData
        {
            SpecificallyImmuneTo = [BuffID.Confused]
        });
    }

    public override void SetDefaults()
    {
        NPC.width = (int)(BaseSize * DrawScale);
        NPC.height = (int)(BaseSize * DrawScale);
        NPC.damage = 0;
        NPC.defense = 10;
        // 生命值按难度：普通 3000 / 专家 3600 / 大师 4590
        NPC.lifeMax = Main.masterMode ? 4590 : Main.expertMode ? 3600 : 3000;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = Item.buyPrice(gold: 2);
        NPC.boss = true;
        NPC.npcSlots = 10f;
        NPC.noGravity = false;
        NPC.noTileCollide = false;
        NPC.BossBar = ModContent.GetInstance<BigTrashickenBossBar>();
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
        => bestiaryEntry.Info.AddRange([BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface, new FlavorTextBestiaryInfoElement("Mods.MatterRecord.Bestiary.BigTrashicken")]);

    /// <summary>大垃鸡不主动攻击玩家，永远没有碰撞伤害；伤害只来自激光弹幕。</summary>
    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return false;
    }

    /// <summary>大垃鸡的接触伤害永远不作用于垃鸡：它们会被强制成敌对形态，但绝不该被自己人撞死。</summary>
    public override bool CanHitNPC(NPC target) => target.type != ModContent.NPCType<Trashicken>();

    public override void OnKill()
    {
        TrashickenWorld.InvalidateBigActive();
        TrashickenWorld.MarkBigTrashickenDefeated();
    }

    /// <summary>出场提示：和原版 Boss 一样播「XX已苏醒」。</summary>
    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Main.NewText(Language.GetTextValue("Announcement.HasAwoken", NPC.FullName), new Color(175, 75, 255));
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ItemID.DirtBlock, 1, 30, 60));
        npcLoot.Add(ItemDropRule.OneFromOptions(1, ItemID.OldShoe, ItemID.FishingSeaweed, ItemID.TinCan));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<TrashickenRemote>(), 1));
    }

    public override void AI()
    {
        if (NPC.target < 0 || NPC.target == 255 || Main.player[NPC.target].dead || !Main.player[NPC.target].active)
            NPC.TargetClosest();

        Player player = Main.player[NPC.target];
        if (player.dead)
        {
            NPC.velocity.X *= 0.95f;
            NPC.EncourageDespawn(10);
            return;
        }

        if (Authority)
        {
            TickDamageAndSpawns();
            if (_laserCooldown > 0) _laserCooldown--;
            if (_ignoreTimer > 0) _ignoreTimer--;
            if (_hookCooldown > 0) _hookCooldown--;
        }

        if (State != StateLaser)
            _laserTimer = 0;

        // 激光优先于吃垃圾：否则附近总有垃圾，永远不会开激光
        if (Authority)
            TryStartLaser(player);

        switch (State)
        {
            case StateLaser:
                UpdateLaser();
                break;
            case StateEat:
                UpdateEat();
                break;
            default:
                UpdateWander();
                break;
        }

        // 激光/吃垃圾期间朝向由对应状态逻辑控制，别让残留速度改回去
        if (State != StateLaser && State != StateEat && Math.Abs(NPC.velocity.X) > 0.1f)
            NPC.direction = NPC.velocity.X > 0f ? 1 : -1;

        if (Authority && Main.GameUpdateCount % 30 == 0)
            NPC.netUpdate = true;

        if (!NPC.noGravity)
            Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
    }

    // ========== 受伤生成 ==========
    /// <summary>仅决策端调用。每累计损失 5% 最大生命生成一只垃鸡。</summary>
    private void TickDamageAndSpawns()
    {
        if (_lastLife < 0 || _lastLife > NPC.lifeMax)
            _lastLife = NPC.life;

        int lost = _lastLife - NPC.life;
        if (lost > 0)
        {
            _damageAccum += lost;
            int step = Math.Max(1, NPC.lifeMax / 20);
            while (_damageAccum >= step)
            {
                _damageAccum -= step;
                SpawnTrashicken(NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.4f, 30f));
            }
        }
        _lastLife = NPC.life;
    }

    private void SpawnTrashicken(Vector2 position)
    {
        if (!Authority)
            return;

        int type = ModContent.NPCType<Trashicken>();
        if (NPC.CountNPCS(type) >= Trashicken.MaxTotalCount)
            return;

        // 从大垃鸡中心出现
        Vector2 spawnPos = NPC.Center;
        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, type);
        if (index >= Main.maxNPCs)
            return;

        NPC chick = Main.npc[index];
        // 弹跳孵化：ai[0] 存剩余反弹次数（vanilla 同步），结束后恢复可攻击
        chick.ai[0] = Trashicken.SpawnBounceCount;
        // 向上弹出 + 朝偏移方向甩一点水平速度
        float dirX = Math.Sign(position.X - NPC.Center.X);
        if (dirX == 0) dirX = (Main.rand.NextBool() ? 1 : -1);
        chick.velocity = new Vector2(dirX * Main.rand.NextFloat(2f, 4f), -Trashicken.SpawnPopUpSpeed);
        chick.netUpdate = true;

        // NewNPC 不会自动同步；ai[0] 在 SyncNPC 包里，velocity 走 netUpdate
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
    }

    // ========== 状态：闲逛 ==========
    private void UpdateWander()
    {
        // 钩爪还在外面（伸出或拖回）时完全站定，等钩爪回到腹部才继续行动
        if (HookActive())
        {
            NPC.velocity.X = 0f;
            return;
        }

        if (Authority)
        {
            // 附近有垃圾就先去吃（跳过被其他大垃鸡锁定的垃圾）
            int garbage = TrashickenGarbage.Find(NPC, TrashickenGarbage.SearchDistance, _ignoreTimer > 0 ? _ignoredItem : -1, skipBigLocked: true);
            if (garbage >= 0)
            {
                GarbageTarget = garbage;
                _eatTimer = 0;
                State = StateEat;
                return;
            }

            // 这一步闲逛走完了，随机换下一拍：多数时间慢慢走，偶尔停下发呆
            if (--_wanderTimer <= 0)
            {
                _wanderTimer = Main.rand.Next(WanderMinTime, WanderMaxTime);
                WanderDir = Main.rand.NextFloat() < WanderIdleChance
                    ? 0
                    : Main.rand.NextBool() ? -1 : 1;
            }
        }

        if (WanderDir == 0)
        {
            NPC.velocity.X *= 0.85f;
            return;
        }

        WalkTowards(NPC.Center.X + WanderDir * 256f, WanderSpeed, 0.1f);

        // 闲逛撞墙：多半跳一下翻过去，偶尔嫌烦直接掉头
        if (Authority && NPC.collideY && NPC.collideX)
        {
            if (Main.rand.NextBool(3))
                WanderDir = -WanderDir;
            else
                NPC.velocity.Y = -9f;

            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    /// <summary>仅决策端调用。二阶段（生命低于一半）、冷却好了、玩家在范围内且自己站在地上时，切入激光状态。</summary>
    private void TryStartLaser(Player player)
    {
        if (State == StateLaser || _laserCooldown > 0)
            return;

        if (NPC.life >= NPC.lifeMax / 2)
            return;

        if (!NPC.collideY && NPC.velocity.Y != 0f)
            return;

        if (player.Distance(NPC.Center) > LaserTriggerRange)
            return;

        // 激光优先，打断吃垃圾
        GarbageTarget = -1;
        State = StateLaser;
        _laserTimer = 0;
    }

    // ========== 状态：吃垃圾 ==========
    private void UpdateEat()
    {
        int index = GarbageTarget;

        // 朝向目标垃圾（各端同算，像激光状态一样同步朝向）。即使钩爪已射出也保持面向垃圾方向。
        if (index >= 0 && index < Main.maxItems && Main.item[index].active)
        {
            int face = Math.Sign(Main.item[index].Center.X - NPC.Center.X);
            if (face != 0)
            {
                NPC.direction = face;
                NPC.spriteDirection = face;
            }
        }

        // 钩爪一旦射出，整个发射→飞行→抓取→回收途中都保持站立，等钩爪回到腹部由 OnHookReturn 切状态。
        // 这期间即使垃圾被钩爪抓掉（item.active=false）也不提前切走，避免"抓到就走"。
        if (HookActive())
        {
            NPC.velocity.X = 0f;
            return;
        }

        if (index < 0 || index >= Main.maxItems || !TrashickenGarbage.IsValid(Main.item[index]))
        {
            if (Authority)
            {
                GarbageTarget = -1;
                State = StateWander;
            }
            return;
        }

        Item target = Main.item[index];
        float dist = NPC.Distance(target.Center);

        // 已经很近了就直接吃
        if (dist < EatDistance)
        {
            if (Authority)
                Absorb(target);
            return;
        }

        // 垃圾进了钩爪射程或钩爪还在外面时完全站定，等钩爪回到腹部才继续；否则先走近
        bool hookOut = HookActive();
        bool inRange = dist < HookRange;
        if (inRange || hookOut)
            NPC.velocity.X = 0f;
        else
            WalkTowards(target.Center.X, 2.2f, 0.2f);

        if (!Authority)
            return;

        if (!inRange && !hookOut && NPC.collideY && (NPC.collideX || target.Center.Y < NPC.Center.Y - 40f))
        {
            NPC.velocity.Y = -9f;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }

        if (++_eatTimer > EatGiveUpTime)
        {
            IgnoreGarbage(index);
            return;
        }

        if (inRange && _hookCooldown <= 0 && !HookActive())
            FireHook();
    }

    /// <summary>仅决策端调用。放弃这件垃圾一段时间。</summary>
    private void IgnoreGarbage(int index)
    {
        _ignoredItem = index;
        _ignoreTimer = IgnoreTime;
        GarbageTarget = -1;
        State = StateWander;
    }

    private bool HookActive()
    {
        int hookType = ModContent.ProjectileType<BigTrashickenHook>();
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.type == hookType && (int)projectile.ai[0] == NPC.whoAmI)
                return true;

        return false;
    }

    private void FireHook()
    {
        Vector2 belly = BellyPosition();
        Item item = Main.item[GarbageTarget];
        Vector2 dir = (item.Center - belly).SafeNormalize(new Vector2(NPC.direction == 0 ? 1 : NPC.direction, 0f));

        int index = Projectile.NewProjectile(NPC.GetSource_FromAI(), belly, dir * 9f,
            ModContent.ProjectileType<BigTrashickenHook>(), 0, 0f, Main.myPlayer, NPC.whoAmI);

        if (index >= 0 && index < Main.maxProjectiles && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, number: index);

        _hookCooldown = HookCooldownTime;
    }

    /// <summary>钩爪回到嘴里时由钩爪调用（决策端）。抓到东西才回血。</summary>
    public void OnHookReturn(bool caughtItem)
    {
        if (!Authority)
            return;

        if (caughtItem)
            HealFromGarbage();

        // 抓回来时可能已经转去放激光了，别打断
        if (State == StateEat)
        {
            GarbageTarget = -1;
            State = StateWander;
        }
    }

    /// <summary>仅决策端调用。吃掉垃圾：回复 5% 生命，溢出每 50 点生成一只垃鸡。</summary>
    private void Absorb(Item garbage)
    {
        garbage.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, number: garbage.whoAmI);

        HealFromGarbage();

        GarbageTarget = -1;
        State = StateWander;
    }

    /// <summary>仅决策端调用。回复 5% 生命，溢出转化垃鸡。</summary>
    private void HealFromGarbage()
    {
        int heal = Math.Max(1, NPC.lifeMax / 20);
        int before = NPC.life;
        NPC.life = Math.Min(NPC.lifeMax, before + heal);
        NPC.HealEffect(heal);
        NPC.netUpdate = true;

        TrashickenEffectPacket.Play(TrashickenEffectKind.Eat, NPC.Center);

        int overflow = before + heal - NPC.lifeMax;
        if (overflow > 0)
        {
            _overflowAccum += overflow;
            while (_overflowAccum >= OverflowPerSpawn)
            {
                _overflowAccum -= OverflowPerSpawn;
                SpawnTrashicken(NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.4f, 30f));
            }
        }
    }

    // ========== 状态：激光 ==========
    private void UpdateLaser()
    {
        NPC.velocity.X *= 0.8f;
        _laserTimer++;

        // 朝向与激光保持一致：方向在星芒出现帧已锁死，蓄力和开火期间都跟光束走；
        // 弹幕还没到手时（首帧/客户端同步延迟）退回面向玩家，下帧就会对上。
        Vector2 aim = Vector2.Zero;
        Projectile laser = FindLaser();
        if (laser != null)
            aim = laser.velocity;
        else if (_laserTimer < LaserChargeTime)
        {
            Player p = Main.player[NPC.target];
            if (p.active && !p.dead)
                aim = p.Center - MouthPosition();
        }

        int face = Math.Sign(aim.X);
        if (face != 0)
        {
            NPC.direction = face;
            NPC.spriteDirection = face;
        }

        // 蓄力阶段的嘴部预警光点（橙色，和光束同色系）
        if (_laserTimer < LaserChargeTime && _laserTimer % 3 == 0)
        {
            Dust dust = Dust.NewDustPerfect(MouthPosition(), DustID.Torch, Main.rand.NextVector2Circular(2f, 2f), 100, default, 1.6f);
            dust.noGravity = true;
        }

        if (Main.netMode != NetmodeID.Server && _laserTimer % 30 == 0)
            SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.2f, Volume = 0.6f }, MouthPosition());

        if (!Authority)
            return;

        // 激光弹幕从蓄力第一帧就存在，由它自己画蓄力和开火
        if (_laserTimer == 1)
            SpawnLaser();

        if (_laserTimer >= LaserChargeTime + LaserDuration)
        {
            State = StateWander;
            _laserTimer = 0;
            _laserCooldown = LaserCooldownTime;
        }
    }

    /// <summary>找自己射出的激光弹幕，没有（还没生成或已被销毁）返回 null。各端通用。</summary>
    private Projectile FindLaser()
    {
        int laserType = ModContent.ProjectileType<BigTrashickenLaser>();
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.type == laserType && (int)projectile.ai[0] == NPC.whoAmI)
                return projectile;

        return null;
    }

    /// <summary>蓄力星芒出现的那一帧生成激光弹幕，方向当场锁定玩家位置，之后整场不再追踪（蓄力特效由弹幕自己画）。</summary>
    private void SpawnLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Player player = Main.player[NPC.target];
        Vector2 mouth = MouthPosition();
        Vector2 dir = (player.Center - mouth).SafeNormalize(new Vector2(NPC.direction == 0 ? 1 : NPC.direction, 0f));

        int index = Projectile.NewProjectile(NPC.GetSource_FromAI(), mouth, dir, ModContent.ProjectileType<BigTrashickenLaser>(), LaserDamage, 4f, Main.myPlayer, NPC.whoAmI);
        if (index >= 0 && index < Main.maxProjectiles && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, number: index);
    }

    /// <summary>激光发射点（嘴尖）：TrashickenFight frame1 像素 (0,13)。</summary>
    public static Vector2 MouthPositionOf(NPC boss)
    {
        int face = boss.spriteDirection;
        if (face == 0) face = boss.direction;
        if (face == 0) face = 1;

        return boss.Bottom + new Vector2(
            -face * (LaserMarkX - FrameHalfWidth) * DrawScale,
            boss.gfxOffY + FeetPadding * DrawScale + (LaserMarkY - FrameFullHeight) * DrawScale);
    }

    private Vector2 MouthPosition() => MouthPositionOf(NPC);

    /// <summary>钩爪发射点（腹部开口）：TrashickenFight frame0 像素 (9,24)。</summary>
    public static Vector2 BellyPositionOf(NPC boss)
    {
        int face = boss.spriteDirection;
        if (face == 0) face = boss.direction;
        if (face == 0) face = 1;

        return boss.Bottom + new Vector2(
            -face * (HookMarkX - FrameHalfWidth) * DrawScale,
            boss.gfxOffY + FeetPadding * DrawScale + (HookMarkY - FrameFullHeight) * DrawScale);
    }

    private Vector2 BellyPosition() => BellyPositionOf(NPC);

    // ========== 移动 ==========
    private void WalkTowards(float targetX, float maxSpeed, float accel)
    {
        float dx = targetX - NPC.Center.X;
        if (Math.Abs(dx) > 8f)
            NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X + Math.Sign(dx) * accel, -maxSpeed, maxSpeed);
        else
            NPC.velocity.X *= 0.8f;
    }

    // ========== 表现 ==========
    public override void FindFrame(int frameHeight)
    {
        if (Math.Abs(NPC.velocity.X) <= 0.5f)
        {
            _animFrame = 5;
            NPC.frameCounter = 0;
            NPC.frame.Y = _animFrame * frameHeight;
            return;
        }

        if (_animFrame > 5)
            _animFrame = 0;

        NPC.frameCounter += 0.5f + Math.Abs(NPC.velocity.X) * 0.5f;
        if (NPC.frameCounter >= 10f)
        {
            NPC.frameCounter = 0;
            _animFrame = _animFrame >= 5 ? 0 : _animFrame + 1;
        }
        NPC.frame.Y = _animFrame * frameHeight;
    }

    public override void PostAI()
    {
        // 激光/吃垃圾期间朝向已在对应状态逻辑里对齐目标，跳过速度转朝向
        if (State == StateLaser || State == StateEat)
            return;

        if (Math.Abs(NPC.velocity.X) > 0.1f)
            NPC.spriteDirection = NPC.velocity.X > 0f ? 1 : -1;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture;
        Rectangle frame;

        // 吃垃圾/激光是站立特写，改用 TrashickenFight 的对应帧（单帧尺寸与垃鸡一致，36x36）
        if (State == StateEat || State == StateLaser)
        {
            _fightAsset ??= ModContent.Request<Texture2D>("MatterRecord/Contents/Trashicken/TrashickenFight", AssetRequestMode.ImmediateLoad);
            texture = _fightAsset.Value;
            int frameHeight = texture.Height / 2;
            int index = State == StateLaser ? 1 : 0; // 0 = 吃垃圾（腹部开口），1 = 激光（张嘴）
            frame = new Rectangle(0, index * frameHeight, texture.Width, frameHeight);
        }
        else
        {
            texture = TextureAssets.Npc[Type].Value;
            frame = NPC.frame;
        }

        Vector2 origin = new(frame.Width / 2f, frame.Height);
        SpriteEffects effects = NPC.spriteDirection < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

        // 帧底有 FeetPadding 行透明留白，往下补 DrawScale 倍，脚才和碰撞箱底对齐
        Vector2 position = NPC.Bottom - screenPos + new Vector2(0f, NPC.gfxOffY + FeetPadding * DrawScale);
        spriteBatch.Draw(texture, position, frame, NPC.GetAlpha(drawColor), NPC.rotation, origin, DrawScale, effects, 0f);
        return false;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        int count = NPC.life <= 0 ? 40 : 6;
        for (int i = 0; i < count; i++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GreenTorch, hit.HitDirection * 2f, -1f);

        if (NPC.life <= 0)
            SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
    }
}
