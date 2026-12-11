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

    /// <summary>镜头追向垃鸡的速度（每帧比例）。</summary>
    private const float FollowLerp = .15f;

    /// <summary>本帧是否刚进入运镜，用来把当前镜头作为起点。</summary>
    private bool _cameraActive;

    /// <summary>自己维护的镜头位置。ModifyScreenPosition 每帧都会从玩家视角重算，不能直接拿 Main.screenPosition 反复 lerp。</summary>
    private Vector2 _cameraPosition;

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer || !TrashickenWorld.EvolveActive)
        {
            _cameraActive = false;
            return;
        }

        if (Vector2.DistanceSquared(Player.Center, TrashickenWorld.EvolveCenter) > FocusRange * FocusRange)
        {
            _cameraActive = false;
            return;
        }

        // 让垃鸡严格居中
        Vector2 wanted = TrashickenWorld.EvolveCenter - new Vector2(Main.screenWidth, Main.screenHeight) * .5f;

        if (!_cameraActive)
        {
            _cameraActive = true;
            _cameraPosition = Main.screenPosition;
        }

        _cameraPosition = Vector2.Lerp(_cameraPosition, wanted, FollowLerp);
        Main.screenPosition = _cameraPosition;
    }
}
