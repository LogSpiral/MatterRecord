using Microsoft.Xna.Framework;
using Terraria.Localization;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 垃鸡遥控器：左键在鼠标处生成一只垃鸡；右键在 和平 / 进攻 之间切换世界里所有垃鸡的形态。
/// <para>大垃鸡存在时无法使用（此时所有垃鸡被强制为自爆形态）。</para>
/// <para>联机下生成走 DragonLens 方式：所有端本地 NewNPC，不走 SyncNPC。</para>
/// </summary>
public class TrashickenRemote : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 30;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = 20;
        Item.useAnimation = 20;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(0, 1, 0, 0);
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player) => !TrashickenWorld.BigActive;

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return true;

        if (player.altFunctionUse == 2)
            CycleForm();
        else
            SpawnAtCursor(player);

        return true;
    }

    private static void CycleForm()
    {
        var next = TrashickenWorld.Form == TrashickenForm.Peaceful ? TrashickenForm.Hunter : TrashickenForm.Peaceful;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            TrashickenFormRequest.Get(next).Send();
        else
            TrashickenWorld.SetForm(next);

        string formName = Language.GetTextValue("Mods.MatterRecord.Trashicken.Form." + next);
        Main.NewText(Language.GetTextValue("Mods.MatterRecord.Trashicken.FormChanged", formName), Color.LightGreen);
    }

    private static void SpawnAtCursor(Player player)
    {
        // 参照 DragonLens：所有端本地 NewNPC，不靠 SyncNPC 同步。
        // Spawn 内部用 runLocally:true，客户端本地生成 + 发包；服务器转发排除发送者；其他客户端本地生成。
        // 单人模式下只本地生成。
        TrashickenSpawnRequest.Spawn(Main.MouseWorld);
    }

    /// <summary>背包内右键始终可用：切换「大垃鸡不再生成」。</summary>
    public override bool CanRightClick() => true;

    /// <summary>背包内右键不消耗本体（参考浮士德写法）。</summary>
    public override bool ConsumeItem(Player player) => false;

    /// <summary>
    /// 背包内右键：切换大垃鸡生成开关。关掉后垃鸡吃垃圾只成长、不转化成大垃鸡。
    /// <para>判定与执行参考浮士德的 CanRightClick + RightClick 写法；真正的世界状态由服务器持有。</para>
    /// </summary>
    public override void RightClick(Player player)
    {
        bool next = !TrashickenWorld.BigSpawnDisabled;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            TrashickenBigSpawnRequest.Get(next).Send();
        else
            TrashickenWorld.SetBigSpawnDisabled(next);

        Main.NewText(Language.GetTextValue(next
            ? "Mods.MatterRecord.Trashicken.BigSpawnDisabled"
            : "Mods.MatterRecord.Trashicken.BigSpawnEnabled"), Color.LightGreen);

        base.RightClick(player);
    }
}
