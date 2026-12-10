using System;
using Microsoft.Xna.Framework;
using Terraria.GameContent.ItemDropRules;

namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    public const float ExplosionRadius = 113f;
    private const float DetonateDistance = 20f;

    /// <summary>自爆索敌半径：玩家进这个范围才会冲过去，方便勾引或远程消耗。</summary>
    private const float KamikazeAggroDistance = 256f;

    /// <summary>爆炸伤害 = 最大生命值 × 6，不设上限。</summary>
    private int ExplosionDamage => NPC.lifeMax * 6;

    /// <summary>自爆形态：优先级从高到低——冲向玩家自爆 > 分裂 > 吃垃圾成长 > 闲逛。和平 AI 全保留，只是让位于自爆。</summary>
    private void UpdateKamikaze()
    {
        // 最高优先级：玩家进入索敌半径就冲过去贴脸引爆，此时吃垃圾、分裂都让路
        Player target = FindClosestPlayer(NPC.Center, KamikazeAggroDistance);
        if (target != null)
        {
            SetFlying(true);

            // 玩家位置两端一致，所以追击两端同算；只有引爆由决策端判断
            if (Authority && NPC.Distance(target.Center) < DetonateDistance)
            {
                Detonate();
                return;
            }

            FlyToward(target.Center, 6f, 3f, 100f);
            return;
        }

        // 玩家不在索敌范围：和平行为照旧——分裂、吃垃圾成长（含转化大垃鸡）、闲逛
        if (TrySplit()) return;
        if (!ChaseGarbage()) Wander();
    }

    private static Player FindClosestPlayer(Vector2 from, float maxDistance)
    {
        Player best = null;
        float bestDist = maxDistance;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.ghost) continue;

            float dist = Vector2.Distance(from, player.Center);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = player;
            }
        }
        return best;
    }

    /// <summary>自爆走正常的死亡流程，掉落与爆炸都在 OnKill 里处理。ai[1]=1 标记自爆，OnKill 用它区分自爆 vs 被击杀。</summary>
    private void Detonate()
    {
        NPC.ai[1] = 1;
        NPC.life = 0;
        NPC.checkDead();
        NPC.netUpdate = true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ItemID.DirtBlock, 3, 3, 5));
        npcLoot.Add(ItemDropRule.OneFromOptions(5, ItemID.OldShoe, ItemID.FishingSeaweed, ItemID.TinCan));
    }

    /// <summary>
    /// 死亡爆炸。自爆（ai[1]=1）直接生成爆炸弹幕；被击杀（ai[1]=0）先生成沙滩球弹幕弹跳 6 秒，
    /// 在弹幕最终位置爆炸。爆炸弹幕 <see cref="TrashickenExplosion"/> 伤害走标准流程（受防御、iframes）。
    /// 沙滩球分支的爆炸能伤大垃鸡，自爆分支不伤（保留同一阵营设定）。
    /// </summary>
    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        bool kamikaze = TrashickenWorld.EffectiveForm == TrashickenForm.Kamikaze;
        int damage = ExplosionDamage;
        int maxSize = (int)(ExplosionRadius * 2f);

        if (NPC.ai[1] == 1f)
        {
            // 自爆死亡：原地直接爆炸
            SpawnExplosion(NPC.Center, damage, maxSize, kamikaze);
        }
        else
        {
            // 被击杀死亡：生成"爆炸鸡"弹幕，像沙滩球一样弹跳滚动 6 秒后在最终位置爆炸
            Vector2 ballVel = new Vector2(Main.rand.NextFloat(-4f, 4f), -Main.rand.NextFloat(5f, 8f));
            int ball = Projectile.NewProjectile(NPC.GetSource_Death(), NPC.Center, ballVel,
                ModContent.ProjectileType<TrashickenBeachBall>(), damage, 0f, Main.myPlayer, maxSize, 0f, kamikaze ? 1f : 0f);
            if (ball >= 0 && ball < Main.maxProjectiles && Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncProjectile, number: ball);
        }
    }

    /// <summary>生成爆炸弹幕 + 播放爆炸效果。自爆和沙滩球延迟爆炸共用。</summary>
    private void SpawnExplosion(Vector2 center, int damage, int maxSize, bool kamikaze)
    {
        int index = Projectile.NewProjectile(NPC.GetSource_Death(), center, Vector2.Zero,
            ModContent.ProjectileType<TrashickenExplosion>(), damage, 8f, Main.myPlayer, maxSize, 0f, kamikaze ? 1f : 0f);

        if (index >= 0 && index < Main.maxProjectiles && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, number: index);

        TrashickenEffectPacket.Play(TrashickenEffectKind.Explosion, center);
    }
}
