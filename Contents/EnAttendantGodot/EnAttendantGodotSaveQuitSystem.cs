using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MatterRecord.Contents.EnAttendantGodot;

/// <summary>
/// 「等待戈多」的获取方式：单人点击“保存并退出”时发放。
/// <para>多人交给服务器端 <see cref="EnAttendantGodotSaveQuitPlayer.PreSavePlayer"/> 处理。</para>
/// </summary>
public class EnAttendantGodotSaveQuitSystem : ModSystem
{
    public override void PreSaveAndQuit()
    {
        // 多人客户端改本地背包不会被服务器保存，交给服务器端发放。
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;

        EnAttendantGodotSaveQuitPlayer.TryGrant(Main.LocalPlayer);
    }
}
