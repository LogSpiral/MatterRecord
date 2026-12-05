using MatterRecord.Contents.Recorder;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MatterRecord.Contents.EnAttendantGodot;

/// <summary>
/// 「等待戈多」的获取方式：玩家退出并保存角色时发放，只放进主背包。
/// <para>单人由 <see cref="EnAttendantGodotSaveQuitSystem.PreSaveAndQuit"/> 在主线程调用；
/// 服务器端靠 SavePlayer / 断开钩子。</para>
/// <para>去重逻辑直接复用记录系统（<see cref="RecorderSystem.ShouldSpawnRecordItem{T}"/>）：
/// 世界内冷却中、记录已解锁、任意在线玩家已经持有，都不会发放，
/// 和福尔摩斯探案集等其他事象记录的获取方式保持一致。</para>
/// </summary>
public class EnAttendantGodotSaveQuitPlayer : ModPlayer
{
    /// <summary>主背包格数。50 格之后是钱币、弹药等特殊槽，不算玩家能翻到的主背包。</summary>
    internal const int MainInventorySlots = 50;

    public override void PreSavePlayer()
    {
        // 多人客户端不写本地角色存档（ServerSideCharacter），不会走到这里；
        // 单人、服务器、Host & Play 的服务器端保存都会到这里。
        TryGrant(Player);
    }

    public override void PlayerDisconnect()
    {
        // 服务器端断开钩子；客户端也会收到别人的断开，别在客户端本地发。
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            return;

        TryGrant(Player);
    }

    /// <summary>
    /// 尝试把《等待戈多》放进玩家主背包。
    /// <para>以下情况直接跳过：世界内冷却中、记录已解锁、任意在线玩家已有、主背包没有空位。</para>
    /// </summary>
    internal static void TryGrant(Player player)
    {
        // 检查冷却、解锁状态、在线玩家是否已持有
        if (!RecorderSystem.ShouldSpawnRecordItem<EnAttendantGodot>())
            return;

        int itemType = ModContent.ItemType<EnAttendantGodot>();

        // 断开时当前玩家 active 已经是 false，上面的全服查重会漏掉他自己，这里补查一次。
        if (player.HasItemInAnyInventory(itemType))
            return;

        for (int i = 0; i < MainInventorySlots; i++)
        {
            if (!player.inventory[i].IsAir)
                continue;

            player.inventory[i] = new Item(itemType);
            // 5 分钟 = 300 秒 × 60 帧
            RecorderSystem.SetCooldown<EnAttendantGodot>(18000);
            return;
        }
    }
}
