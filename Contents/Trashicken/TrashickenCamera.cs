using Microsoft.Xna.Framework;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 进化动画期间把附近玩家的视角拉过去（参考宝可梦进化的运镜）。
/// 只影响本地玩家，超出 <see cref="FocusRange"/> 的玩家不受影响。
/// </summary>
public class TrashickenCamera : ModPlayer
{
    /// <summary>能触发运镜的距离（像素）。</summary>
    private const float FocusRange = 1000f;

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer || !TrashickenWorld.EvolveActive)
            return;

        if (Vector2.DistanceSquared(Player.Center, TrashickenWorld.EvolveCenter) > FocusRange * FocusRange)
            return;

        Vector2 wanted = TrashickenWorld.EvolveCenter - new Vector2(Main.screenWidth, Main.screenHeight) * .5f;

        // 别把镜头推出世界边界
        Vector2 min = Vector2.Zero;
        Vector2 max = new(Main.maxTilesX * 16f - Main.screenWidth, Main.maxTilesY * 16f - Main.screenHeight);
        wanted = Vector2.Clamp(wanted, min, max);

        Main.screenPosition = Vector2.Lerp(Main.screenPosition, wanted, .12f);
    }
}
