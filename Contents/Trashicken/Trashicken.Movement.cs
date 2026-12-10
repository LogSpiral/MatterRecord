using System;
using Microsoft.Xna.Framework;

namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    private const int IdleTime = 60;
    private const int WanderTime = 180;
    private const float WanderAcceleration = 0.1f;
    private const float WanderMaxSpeed = 2f;
    private const float WalkAcceleration = 0.25f;

    private bool _idle;
    private int _idleTimer;
    private int _wanderTimer;
    private int _wanderDirection = 1;

    /// <summary>没事做时在地面上溜达，走一阵停一阵。速度两端同算；随机与计时只在决策端，结果经 SendExtraAI 同步。</summary>
    private void Wander()
    {
        SetFlying(false);
        if (Authority)
            _trackingTimer = 0;

        // 嵌在图格里时退不出飞行，这时没有重力也没有碰撞，必须主动往上浮
        if (_flying)
        {
            NPC.velocity = new Vector2(0f, -2f);
            return;
        }

        if (_idle)
        {
            NPC.velocity.X *= 0.8f;
            if (Math.Abs(NPC.velocity.X) < 0.3f)
                NPC.velocity.X = 0f;

            if (Authority && ++_idleTimer >= IdleTime)
            {
                _idle = false;
                _idleTimer = 0;
                _wanderTimer = 0;
                _wanderDirection = Main.rand.NextBool() ? 1 : -1;
                NPC.netSpam = 0;
                NPC.netUpdate = true;
            }
            return;
        }

        if (Authority && NPC.collideX)
        {
            _wanderDirection = -_wanderDirection;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }

        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X + _wanderDirection * WanderAcceleration, -WanderMaxSpeed, WanderMaxSpeed);

        if (!Authority)
            return;

        if (NPC.collideY && Main.rand.NextBool(30))
        {
            NPC.velocity.Y = -5f;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }

        if (++_wanderTimer >= WanderTime)
        {
            _idle = true;
            _idleTimer = 0;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    /// <summary>地面走向目标。水平速度两端同算；起跳和改飞只在决策端。</summary>
    private void WalkToward(Vector2 target)
    {
        Vector2 diff = target - NPC.Center;
        float dist = diff.Length();
        if (dist < 0.01f) return;

        float maxSpeed = dist < 100f ? 2.1f : 3f;
        if (Math.Abs(diff.X) < 4f)
        {
            NPC.velocity.X *= 0.6f;
            if (Math.Abs(NPC.velocity.X) < 0.3f)
                NPC.velocity.X = 0f;
        }
        else
            NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X + Math.Sign(diff.X) * WalkAcceleration, -maxSpeed, maxSpeed);

        if (!Authority)
            return;

        // 目标在正上方很高处，走是走不上去的
        if (Math.Abs(diff.X) < 16f && -diff.Y > 120f)
        {
            SetFlying(true);
            return;
        }

        bool targetAbove = target.Y < NPC.Center.Y - 1f;
        if (NPC.collideY && (targetAbove || IsBlockAhead(diff.X)))
        {
            if (IsHeadBlocked() && target.Y < NPC.Center.Y - 80f)
            {
                SetFlying(true);
                return;
            }

            NPC.velocity.Y = target.Y < NPC.Center.Y - 100f ? -7f : -5.5f;
            NPC.netSpam = 0;
            NPC.netUpdate = true;
        }
    }

    /// <summary>直线飞向目标，距离小于 nearRange 时减速。目标位置两端一致，所以结果一致。</summary>
    private void FlyToward(Vector2 target, float speed, float nearSpeed, float nearRange)
    {
        Vector2 diff = target - NPC.Center;
        float dist = diff.Length();
        if (dist > 0.01f)
            diff /= dist;

        NPC.velocity = diff * (dist < nearRange ? nearSpeed : speed);
    }

    private bool IsBlockAhead(float directionX)
        => TrashickenGarbage.IsSolidAt(NPC.Center + new Vector2(Math.Sign(directionX) * 32f, 0f));

    private bool IsHeadBlocked()
        => TrashickenGarbage.IsSolidAt(new Vector2(NPC.Center.X, NPC.Top.Y - 10f))
           || TrashickenGarbage.IsSolidAt(new Vector2(NPC.Left.X + 5f, NPC.Top.Y - 10f))
           || TrashickenGarbage.IsSolidAt(new Vector2(NPC.Right.X - 5f, NPC.Top.Y - 10f));
}
