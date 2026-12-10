using System;
using Microsoft.Xna.Framework;

namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    private const float EatDistance = 25f;
    private const int TargetSwitchCooldownTime = 30;
    private const int MaxTrackingTime = 180;
    private const int SyncInterval = 20;

    /// <summary>每吃一口垃圾长多少最大生命（固定值，不按百分比）。</summary>
    private const int LifePerEat = 2;

    /// <summary>吃垃圾会让最大生命增长；爆炸伤害与最大生命成正比，所以要有上限，防止无限膨胀。</summary>
    private const int MaxLifeCap = 250;

    /// <summary>生命超过这个值就转化为大垃鸡。</summary>
    public const int BigThreshold = 50;

    // 目标索引由决策端写入并同步，客户端只读
    private int _targetItem = -1;
    private int _targetSwitchCooldown;
    private int _trackingTimer;
    private int _syncTimer;

    /// <summary>仅决策端调用。</summary>
    private void TickTimers()
    {
        if (_targetSwitchCooldown > 0) _targetSwitchCooldown--;
        if (_attackCooldown > 0) _attackCooldown--;

        // 两端各自算移动，这里的周期同步只用来纠正累积误差，不必太密
        int interval = NPC.velocity.LengthSquared() > 0.25f ? 12 : SyncInterval;
        if (++_syncTimer >= interval)
        {
            _syncTimer = 0;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    private void ResetTargets()
    {
        _targetItem = -1;
        _targetEnemy = -1;
        _trackingTimer = 0;
        _targetSwitchCooldown = 0;
        _attacking = false;
    }

    private void UpdatePeaceful()
    {
        if (TrySplit()) return;
        if (!ChaseGarbage()) Wander();
    }

    /// <summary>追逐并吃掉垃圾。有目标返回 true，没有返回 false。目标由决策端选，客户端照同步来的目标走。</summary>
    private bool ChaseGarbage()
    {
        if (Authority)
            RefreshGarbageTarget();

        if (_targetItem < 0 || _targetItem >= Main.maxItems || !Main.item[_targetItem].active)
        {
            if (Authority)
                _trackingTimer = 0;
            return false;
        }

        Item target = Main.item[_targetItem];
        if (Authority && NPC.Distance(target.Center) < EatDistance)
        {
            Eat(target);
            return true;
        }

        // 地面追太久还没追上就改飞
        if (Authority && !_flying && ++_trackingTimer >= MaxTrackingTime)
            SetFlying(true);

        if (_flying)
            FlyToward(target.Center - new Vector2(0f, 16f), 4f, 2.4f, 50f);
        else
            WalkToward(target.Center);

        return true;
    }

    /// <summary>仅决策端调用。目标变化时触发同步。</summary>
    private void RefreshGarbageTarget()
    {
        int before = _targetItem;

        if (_targetItem >= 0)
        {
            Item current = Main.item[_targetItem];
            // 目标失效或被大垃鸡抢走（大垃鸡优先）就放弃
            if (!TrashickenGarbage.IsValid(current) || TrashickenGarbage.IsLockedByBig(_targetItem))
            {
                _targetItem = -1;
            }
            else if (_targetSwitchCooldown <= 0)
            {
                int closer = TrashickenGarbage.Find(NPC, NPC.Distance(current.Center), _targetItem, skipBigLocked: true);
                if (closer >= 0)
                {
                    _targetItem = closer;
                    _targetSwitchCooldown = TargetSwitchCooldownTime;
                }
            }
        }

        if (_targetItem < 0)
        {
            _targetItem = TrashickenGarbage.Find(NPC, TrashickenGarbage.SearchDistance, _targetItem, skipBigLocked: true);
            if (_targetItem >= 0)
            {
                _targetSwitchCooldown = TargetSwitchCooldownTime;
                _trackingTimer = 0;
            }
        }

        if (_targetItem != before)
        {
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    /// <summary>仅决策端调用。</summary>
    private void Eat(Item garbage)
    {
        int heal = LifePerEat;
        int newLife = NPC.life + heal;
        if (newLife > NPC.lifeMax)
            NPC.lifeMax = Math.Max(NPC.lifeMax, Math.Min(newLife, MaxLifeCap));

        NPC.life = Math.Min(newLife, NPC.lifeMax);
        NPC.HealEffect(heal);
        NPC.netUpdate = true;

        garbage.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, number: garbage.whoAmI);

        TrashickenEffectPacket.Play(TrashickenEffectKind.Eat, NPC.Center);

        _targetItem = -1;
        _trackingTimer = 0;
        SetFlying(false);

        TryBecomeBig();
    }

    /// <summary>仅决策端调用。生命超过阈值：先播进化动画，动画结束再生成大垃鸡。</summary>
    private void TryBecomeBig()
    {
        // 玩家用遥控器在背包里关掉了大垃鸡生成：只成长不转化
        if (TrashickenWorld.BigSpawnDisabled)
            return;

        if (NPC.life <= BigThreshold)
            return;

        StartEvolve();
    }
}
