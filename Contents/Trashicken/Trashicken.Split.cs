using System;
using Microsoft.Xna.Framework;

namespace MatterRecord.Contents.Trashicken;

public partial class Trashicken
{
    private const int ActiveSplitInterval = 180;
    private const float BaseSplitProbability = 0.05f;

    /// <summary>同一世界里 Trashicken 的总数上限，防止分裂把 NPC 槽位吃光。</summary>
    public const int MaxTotalCount = 40;

    private int _activeSplitTimer;

    /// <summary>
    /// 被动分裂（生命低于一半）与主动分裂（随机，每次耗 10 点生命）。
    /// 发生被动分裂时本体已消失，返回 true，调用方应立即结束本帧 AI。
    /// </summary>
    private bool TrySplit()
    {
        if (!Authority || NPC.CountNPCS(Type) >= MaxTotalCount)
            return false;

        if (NPC.life < NPC.lifeMax * 0.5f)
        {
            Split();
            return true;
        }

        if (++_activeSplitTimer >= ActiveSplitInterval)
        {
            _activeSplitTimer = 0;
            TryActiveSplit();
        }
        return false;
    }

    private void Split()
    {
        int childLife = Math.Clamp(NPC.lifeMax / 2, 1, 100);
        SpawnChild(NPC.Center + new Vector2(-NPC.width, 0f), childLife);
        SpawnChild(NPC.Center + new Vector2(NPC.width, 0f), childLife);

        TrashickenEffectPacket.Play(TrashickenEffectKind.Split, NPC.Center);
        NPC.active = false;
        NPC.netUpdate = true;
    }

    private void TryActiveSplit()
    {
        if (NPC.life <= 10) return;

        float chance = Math.Max(0.01f, BaseSplitProbability / (1f + NPC.CountNPCS(Type) * 0.2f));
        if (Main.rand.NextFloat() >= chance) return;

        NPC.life = Math.Max(1, NPC.life - 10);
        SpawnChild(NPC.Center + Main.rand.NextVector2Circular(50f, 50f), Math.Clamp(NPC.lifeMax / 2, 1, 100));

        TrashickenEffectPacket.Play(TrashickenEffectKind.Split, NPC.Center);
        NPC.netUpdate = true;
    }

    private void SpawnChild(Vector2 position, int life)
    {
        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)position.X, (int)position.Y, Type);
        if (index >= Main.maxNPCs) return;

        NPC child = Main.npc[index];
        child.lifeMax = life;
        child.life = life;

        // NewNPC 不会自动同步；lifeMax 也不在原版同步包里，必须显式发一次
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
    }
}
