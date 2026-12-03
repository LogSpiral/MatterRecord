using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.GameContent;

namespace MatterRecord.Contents.LordOfTheFlies;

/// <summary>
/// 审判模式子弹的概率爆炸：出生时很小，逐帧线性放大到最大范围后消失。
/// <para>伤害走标准弹幕流程（受防御、iframes 影响、每个敌怪只炸一次），不再手动遍历 NPC 调 StrikeNPCDirect。</para>
/// <para>ai[0] = 爆炸半径（像素）；localAI[0] = 已放大帧数（不同步，各端自增）。</para>
/// </summary>
public class LordOfTheFliesExplosion : ModProjectile
{
    private const int StartSize = 24;
    private const int GrowDuration = 10; // 约 0.17 秒放大完成

    /// <summary>
    /// 默认爆炸半径（像素，1 格 = 16px）。判定框是边长 2×半径的正方形，
    /// 所以四个角实际能到 1.41×半径 的距离；要更紧就调小这个值。
    /// </summary>
    public const int DefaultRadius = 40;

    // 贴图复用湮灭弹，PreDraw 返回 false 所以实际不画这张图
    public override string Texture => "MatterRecord/Contents/LordOfTheFlies/AnnihilationBullet";

    private float Radius => Projectile.ai[0] > 0f ? Projectile.ai[0] : DefaultRadius;

    private float Elapsed
    {
        get => Projectile.localAI[0];
        set => Projectile.localAI[0] = value;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = StartSize;
        Projectile.height = StartSize;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = GrowDuration;
        Projectile.DamageType = DamageClass.Ranged;
        // 每个敌怪只被炸一次，避免放大期间多帧重复伤害
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void OnSpawn(IEntitySource source)
    {
        // 出生瞬间的爆点：火焰 + 烟 + 金焰，沿用原来的视觉配比（仅客户端）
        if (Main.netMode != NetmodeID.Server)
        {
            for (int n = 0; n < 30; n++)
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Unit() * 20f,
                    DustID.Torch,
                    Main.rand.NextVector2Unit() * Main.rand.NextFloat(2f, 10f),
                    0,
                    Color.OrangeRed,
                    Main.rand.NextFloat(1f, 2.5f));
                dust.noGravity = true;
            }
            for (int n = 0; n < 15; n++)
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Unit() * 30f,
                    DustID.Smoke,
                    Main.rand.NextVector2Unit() * Main.rand.NextFloat(1f, 5f),
                    0,
                    Color.Gray,
                    Main.rand.NextFloat(1.5f, 3f));
                dust.noGravity = true;
            }
            for (int n = 0; n < 8; n++)
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center + Main.rand.NextVector2Unit() * 10f,
                    DustID.GoldFlame,
                    Main.rand.NextVector2Unit() * Main.rand.NextFloat(1f, 3f),
                    0,
                    Color.White,
                    Main.rand.NextFloat(1f, 2f));
                dust.noGravity = true;
            }
        }

        base.OnSpawn(source);
    }

    public override void AI()
    {
        Elapsed++;
        float progress = MathHelper.Clamp(Elapsed / GrowDuration, 0f, 1f);

        // 线性放大边长，保持中心不动
        Vector2 center = Projectile.Center;
        int size = (int)MathHelper.Lerp(StartSize, Radius * 2f, progress);
        Projectile.width = size;
        Projectile.height = size;
        Projectile.Center = center;

        // 扩散期间继续冒烟，跟着范围铺开
        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Smoke, Scale: 1.4f);
            dust.noGravity = true;
            dust.color = new Color(255, 180, 90);
        }
    }


    public override bool PreDraw(ref Color lightColor) => false;
}
