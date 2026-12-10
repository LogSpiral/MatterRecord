using Microsoft.Xna.Framework;
namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    private const float EnemySearchDistance = 300f;

    /// <summary>
    /// 进攻形态的引爆间距：按敌怪碰撞箱的**表面**算，不是按中心——大碰撞箱的敌人按中心算会被直接钻进去。
    /// 离表面 40 像素就引爆，自身碰撞箱（36，半宽 18）不会和敌人重叠，同时敌人仍在爆炸半径（113）内。
    /// </summary>
    private const float HunterDetonateGap = 40f;
    private const float AttackHoverDistance = 50f;
    private const int AttackCooldownTime = 120;

    // 目标由决策端选并同步，客户端只读
    private int _targetEnemy = -1;
    private int _attackCooldown;

    /// <summary>进攻形态：优先吃垃圾，没垃圾时飞向附近受伤的敌怪，再没有就溜达。</summary>
    private void UpdateHunter()
    {
        if (TrySplit()) return;

        if (ChaseGarbage())
        {
            if (Authority)
                StopAttack();
            return;
        }

        if (Authority)
        {
            if (_targetEnemy < 0 && _attackCooldown <= 0)
            {
                int found = FindInjuredEnemy();
                if (found != _targetEnemy)
                {
                    _targetEnemy = found;
                    NPC.netSpam = 0;
                    NPC.netUpdate = true;
                }
            }

            if (_targetEnemy >= 0 && !IsValidEnemy(Main.npc[_targetEnemy], EnemySearchDistance * 2f))
                StopAttack();
        }

        if (_targetEnemy >= 0 && _targetEnemy < Main.maxNPCs && Main.npc[_targetEnemy].active)
        {
            ChaseEnemy(Main.npc[_targetEnemy]);
            return;
        }

        if (Authority)
            StopAttack();
        Wander();
    }

    private void ChaseEnemy(NPC enemy)
    {
        if (Authority)
        {
            SetFlying(true);
            if (!_attacking)
            {
                _attacking = true;
                NPC.netSpam = 0;
                NPC.netUpdate = true;
            }

            // 进攻形态就是一次性的俯冲自爆：和大垃鸡存在时冲向玩家一样，飞到受伤敌怪身上直接引爆
            if (DistanceToHitbox(NPC.Center, enemy.Hitbox) < HunterDetonateGap)
            {
                Detonate();
                return;
            }
        }
        else if (NPC.Distance(enemy.Center) < AttackHoverDistance)
        {
            NPC.velocity *= 0.9f;
            return;
        }

        FlyToward(enemy.Center, 5f, 3f, 100f);
    }

    /// <summary>仅决策端调用。</summary>
    private void StopAttack()
    {
        bool changed = _attacking || _targetEnemy >= 0;
        if (_attacking)
            _attackCooldown = AttackCooldownTime;

        _attacking = false;
        _targetEnemy = -1;

        if (changed)
        {
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    private int FindInjuredEnemy()
    {
        int best = -1;
        float bestDist = EnemySearchDistance;
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (!IsValidEnemy(other, EnemySearchDistance)) continue;

            float dist = NPC.Distance(other.Center);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = other.whoAmI;
            }
        }
        return best;
    }

    /// <summary>点到矩形（碰撞箱）表面的距离，点在箱内时为 0。</summary>
    private static float DistanceToHitbox(Vector2 point, Rectangle box)
    {
        Vector2 closest = new(
            MathHelper.Clamp(point.X, box.Left, box.Right),
            MathHelper.Clamp(point.Y, box.Top, box.Bottom));
        return Vector2.Distance(point, closest);
    }

    private bool IsValidEnemy(NPC other, float maxDistance)
        => other.active && other.whoAmI != NPC.whoAmI && other.type != Type
           && !other.friendly && !other.townNPC && !other.CountsAsACritter
           && other.life > 0 && other.life < other.lifeMax
           && NPC.Distance(other.Center) <= maxDistance;
}
