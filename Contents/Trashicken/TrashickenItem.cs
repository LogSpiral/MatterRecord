namespace MatterRecord.Contents.Trashicken;

/// <summary>Trashicken 的捕捉物品，也是放置物品：虫网抓到后得到它，使用即在原地放出一只。</summary>
public class TrashickenItem : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToCapturedCritter((short)ModContent.NPCType<Trashicken>());
        Item.value = Item.sellPrice(0, 0, 50, 0);
        Item.rare = ItemRarityID.Blue;
    }
}
