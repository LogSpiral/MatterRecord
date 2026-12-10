using Microsoft.Xna.Framework;

namespace MatterRecord.Contents.Trashicken;

/// <summary>垃鸡系共用：什么算垃圾、往哪儿找。垃鸡和大垃鸡都用这套。</summary>
internal static class TrashickenGarbage
{
    /// <summary>垃鸡和大垃鸡找垃圾的默认搜索半径（像素）。</summary>
    public const float SearchDistance = 500f;

    /// <summary>垃圾：原版物品、低稀有度或低价值、没被埋进实心图格里。</summary>
    public static bool IsValid(Item item)
        => item.active && item.type > ItemID.None && item.type < ItemID.Count
           && (item.rare < ItemRarityID.White || item.value < 100)
           && !IsSolidAt(item.Center);

    public static bool IsSolidAt(Vector2 world)
    {
        Point p = world.ToTileCoordinates();
        if (!WorldGen.InWorld(p.X, p.Y)) return false;

        Tile tile = Framing.GetTileSafely(p.X, p.Y);
        return tile.HasTile && Main.tileSolid[tile.TileType];
    }

    /// <summary>检查某件垃圾是否被任意大垃鸡锁定为目标。排除指定 NPC（调用者自己）。</summary>
    public static bool IsLockedByBig(int itemIndex, int excludeNpcIndex = -1)
    {
        int bigType = ModContent.NPCType<BigTrashicken>();
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type != bigType) continue;
            if (npc.whoAmI == excludeNpcIndex) continue;
            if (npc.ModNPC is BigTrashicken big && big.TargetItem == itemIndex)
                return true;
        }
        return false;
    }

    /// <summary>找离 owner 最近的垃圾，排除 exclude 索引。skipBigLocked=true 时跳过被大垃鸡锁定的垃圾。没有返回 -1。</summary>
    public static int Find(NPC owner, float maxDistance, int exclude = -1, bool skipBigLocked = false)
    {
        int best = -1;
        for (int i = 0; i < Main.maxItems; i++)
        {
            if (i == exclude) continue;
            if (!IsValid(Main.item[i])) continue;
            if (skipBigLocked && IsLockedByBig(i, owner.whoAmI)) continue;

            float dist = owner.Distance(Main.item[i].Center);
            if (dist < maxDistance)
            {
                maxDistance = dist;
                best = i;
            }
        }
        return best;
    }
}
