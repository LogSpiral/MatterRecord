using MatterRecord.Contents.Rarities;
using MatterRecord.Contents.Recorder;

namespace MatterRecord.Contents.TheCountOfMonteCristo
{
    public class TheCountOfMonteCristo : ModItem, IRecordBookItem
    {
        ItemRecords IRecordBookItem.RecordType => ItemRecords.TheCountOfMonteCristo;

        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 32;
            Item.accessory = true;
            Item.rare = ModContent.RarityType<ImmutableQuest>();
            Item.value = Item.buyPrice(copper: 5);
        }

        /// <summary>
        /// 装备期间标记装备状态，供 <see cref="MonteCristoPlayer"/> 判断。
        /// <para>走 <see cref="UpdateAccessory"/> 而不是扫描 <c>Player.armor</c>，是为了让书签栏
        /// 与其他模组的自定义饰品栏也能识别——那些槽位的物品不在 <c>Player.armor</c> 数组里。</para>
        /// </summary>
        /// <param name="player">装备该饰品的玩家。</param>
        /// <param name="hideVisual">饰品是否被隐藏（本饰品无视觉表现，不使用）。</param>
        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            player.GetModPlayer<MonteCristoPlayer>().EquippedThisFrame = true;
        }

        /// <summary>
        /// 注册《基督山伯爵》的「事象记录」配方：书本 + 蜡烛 @ 书架。
        /// 蜡烛取原版普通蜡烛（<see cref="ItemID.Candle"/> = 105），
        /// 与其余事象记录物品保持同一范式（含配置开关条件、禁用拆解）。
        /// </summary>
        public override void AddRecipes()
        {
            // 复用 Utils.cs 中既有的记录物品配方扩展方法，该方法已内置
            // AddIngredient(ItemID.Book) / AddTile(TileID.Bookcases) /
            // AllowingRecordRecipe 条件 / DisableDecraft，无需在此重复书写。
            this.RegisterBookRecipe(ItemID.Candle);
        }
    }
}
