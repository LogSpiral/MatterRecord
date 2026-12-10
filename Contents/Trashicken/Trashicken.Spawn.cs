using Terraria;
using Terraria.ModLoader;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 从大垃鸡身上弹出后的"孵化弹跳"：弹幕式从身上飞出 → 落地反弹 → 反弹次数耗尽后变为可攻击状态。
/// <para>状态存 <c>NPC.ai[0]</c>（vanilla 自动同步）= 剩余落地反弹次数，0 = 已结束、正常活动。</para>
/// <para>生成时由 <see cref="BigTrashicken"/> 设 ai[0] = <see cref="SpawnBounceCount"/> 并给向上初速度。</para>
/// <para>撞地检测在 <see cref="PostAI"/> 里做：vanilla 的 tileCollide 碰撞发生在 AI 之后，PostAI 时 collideY 才是本帧结果。</para>
/// </summary>
public partial class Trashicken
{
    /// <summary>从大垃鸡身上弹出后的落地反弹次数。ai[0] 存剩余"接触地面计数"，每次落地减 1：>1 时反弹，==1 时结束孵化。所以想要 N 次反弹就设 N+1。</summary>
    public const int SpawnBounceCount = 3;  // 反弹 2 次（弹出→落地1反弹→落地2反弹→落地3结束）

    /// <summary>从大垃鸡身上弹出的初速度（向上）。</summary>
    public const float SpawnPopUpSpeed = 9f;

    private const float SpawnBounceSpeed = 7f;  // 落地反弹速度

    /// <summary>孵化超时兜底（帧）：任何边界情况导致卡在孵化状态（如撞天花板无上升沿）时，3 秒后强制结束。</summary>
    private const int SpawnTimeout = 180;

    /// <summary>孵化中：强制地面物理、不可攻击、跳过正常 AI。返回 true = 孵化进行中。</summary>
    private bool UpdateSpawning()
    {
        if (NPC.ai[0] <= 0)
        {
            NPC.localAI[1] = 0f;
            // dontTakeDamage 不在 SyncNPC 包里同步。服务器端 HandleSpawnBounce 清除它后，
            // 客户端只收到 ai[0]=0 的同步，dontTakeDamage 仍是 true。这里强制跟随 ai[0] 清除，
            // 保证各端只要 ai[0] 同步正确，dontTakeDamage 就正确。
            NPC.dontTakeDamage = false;
            return false;
        }

        // 强制地面物理（覆盖 ApplyFlying 的设置），确保重力下落 + 碰撞
        NPC.dontTakeDamage = true;
        NPC.noGravity = false;
        NPC.noTileCollide = false;

        // 水平速度缓慢衰减，让它大致落在大垃鸡脚下附近
        NPC.velocity.X *= 0.96f;

        // 记录碰撞前的垂直速度方向：PreAI 在 vanilla 物理应用前调用，
        // velocity.Y > 0 = 即将下落（可能撞地板），< 0 = 即将上弹（可能撞天花板）。
        // HandleSpawnBounce 用它区分撞地板 vs 撞天花板，避免撞顶消耗反弹次数后卡死。
        NPC.localAI[2] = NPC.velocity.Y;

        // 超时兜底：撞天花板、卡在狭小空间等边界情况会导致没有落地上升沿，ai[0] 永远不减。
        // 3 秒还没正常孵化完就强制结束，让垃鸡恢复正常 AI。
        if (++NPC.localAI[1] >= SpawnTimeout)
        {
            NPC.ai[0] = 0;
            NPC.dontTakeDamage = false;
            NPC.localAI[1] = 0f;
            NPC.netUpdate = true;
        }

        return true;
    }

    /// <summary>PostAI 里检测落地反弹。vanilla 碰撞已处理完，collideY/velocity.Y 是本帧结果。</summary>
    private void HandleSpawnBounce()
    {
        if (NPC.ai[0] <= 0)
            return;

        bool onGround = NPC.collideY;
        bool wasOnGround = NPC.localAI[0] > 0f;
        NPC.localAI[0] = onGround ? 1f : 0f;

        if (onGround && !wasOnGround)
        {
            // localAI[2] = 碰撞前 velocity.Y（UpdateSpawning 里记录的）。
            // < 0 说明是向上弹时撞的（天花板/上方图格），不算落地——不消耗反弹次数，
            // 让重力把它拉下来正常落地。这避免了"弹起撞顶 → collideY 持续 true → 无上升沿 → ai[0] 卡住"。
            if (NPC.localAI[2] < 0f)
                return;

            int remaining = (int)NPC.ai[0];
            if (remaining > 1)
            {
                // 还有反弹次数：重新弹起
                NPC.velocity.Y = -SpawnBounceSpeed;
                NPC.ai[0] = remaining - 1;
                NPC.netUpdate = true;
            }
            else
            {
                // 最后一次落地：结束孵化，恢复正常可攻击状态
                NPC.velocity.Y = 0f;
                NPC.ai[0] = 0;
                NPC.dontTakeDamage = false;
                NPC.localAI[1] = 0f;
                NPC.netUpdate = true;
            }
        }
    }

    // 孵化期间不可被攻击（双保险：dontTakeDamage + 这两个钩子）
    public override bool? CanBeHitByItem(Player player, Item item)
        => NPC.ai[0] > 0 ? false : null;

    public override bool? CanBeHitByProjectile(Projectile proj)
        => NPC.ai[0] > 0 ? false : null;
}
