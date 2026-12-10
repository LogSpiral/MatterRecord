using System;

namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    /// <summary>低于这个水平速度就算站着，避免减速尾巴上原地踏步。</summary>
    private const float WalkAnimMinSpeed = 0.5f;

    private int _animFrame;

    // 帧布局：0~5 地面行走（5 同时是站立帧），6~10 飞行。
    // 只看速度和飞行状态，客户端不需要额外的同步字段。
    public override void FindFrame(int frameHeight)
    {
        int first, last;
        float step;
        const float interval = 10f;

        if (_flying)
        {
            first = 6;
            last = TotalFrames - 1;
            step = 1.25f;
        }
        else if (Math.Abs(NPC.velocity.X) > WalkAnimMinSpeed)
        {
            first = 0;
            last = 5;
            // 走得越快脚越快，和位移匹配
            step = 0.5f + Math.Abs(NPC.velocity.X) * 0.5f;
        }
        else
        {
            _animFrame = 5;
            NPC.frameCounter = 0;
            NPC.frame.Y = _animFrame * frameHeight;
            return;
        }

        if (_animFrame < first || _animFrame > last)
            _animFrame = first;

        NPC.frameCounter += step;
        if (NPC.frameCounter >= interval)
        {
            NPC.frameCounter = 0;
            _animFrame = _animFrame >= last ? first : _animFrame + 1;
        }
        NPC.frame.Y = _animFrame * frameHeight;
    }

    public override void PostAI()
    {
        // 先处理孵化弹跳（可能修改 velocity），再算朝向
        HandleSpawnBounce();

        if (Math.Abs(NPC.velocity.X) > 0.1f)
            NPC.spriteDirection = NPC.velocity.X > 0f ? 1 : -1;
    }
}
