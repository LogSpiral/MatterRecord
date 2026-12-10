using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 大垃鸡嘴里的激光：蓄力 → 开火。绘制照灾厄 BrimstoneRay / AresDeathBeam 的做法，
/// 用 起点 / 中段 / 终点 三张自带贴图沿方向平铺，不依赖着色器和原版 Extra 贴图；
/// 长度用 Collision.LaserScan 量到墙为止，由大垃鸡的激光状态控制存亡。
/// </summary>
public class BigTrashickenLaser : ModProjectile
{
    private const float MaxLength = 2400f;
    private const string Folder = "MatterRecord/Contents/Trashicken/";

    private int BossIndex => (int)Projectile.ai[0];

    private BigTrashicken Boss
    {
        get
        {
            int index = BossIndex;
            if (index < 0 || index >= Main.maxNPCs) return null;
            return Main.npc[index].active ? Main.npc[index].ModNPC as BigTrashicken : null;
        }
    }

    private float BeamLength
    {
        get => Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    private static Asset<Texture2D> _midAsset;
    private static Asset<Texture2D> _endAsset;

    public override void Unload()
    {
        _midAsset = null;
        _endAsset = null;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4000;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = 600;
    }

    public override void AI()
    {
        BigTrashicken big = Boss;
        if (big == null || (int)big.NPC.ai[0] != BigTrashicken.StateLaser)
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = BigTrashicken.MouthPositionOf(big.NPC);
        Projectile.timeLeft = 600;

        if (big.LaserTimer < BigTrashicken.LaserChargeTime)
        {
            BeamLength = 0f;
            return;
        }

        // 方向在出生帧（蓄力星芒出现）就锁死在玩家当时的位置上，之后整场不再追踪；这里不动 velocity。
        // 蓄力期间 BeamLength 为 0，玩家只看到星芒提示，看不到预瞄方向。

        Vector2 unit = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float[] samples = new float[3];
        Collision.LaserScan(Projectile.Center, unit, 24f, MaxLength, samples);
        BeamLength = (samples[0] + samples[1] + samples[2]) / 3f;

        Lighting.AddLight(Projectile.Center, 1.2f, 0.9f, 0.4f);
        if (BeamLength > 1f && Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center + unit * BeamLength, DustID.Torch, Main.rand.NextVector2Circular(4f, 4f), 100, default, 1.5f);
            dust.noGravity = true;
        }
    }

    public override bool ShouldUpdatePosition() => false;

    // 激光只伤玩家，不伤任何 NPC
    public override bool? CanHitNPC(NPC target) => false;

    public override bool? CanDamage()
    {
        BigTrashicken big = Boss;
        return big != null && big.LaserTimer >= BigTrashicken.LaserChargeTime;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        BigTrashicken big = Boss;
        if (big == null || big.LaserTimer < BigTrashicken.LaserChargeTime || BeamLength <= 1f)
            return false;

        Vector2 start = Projectile.Center;
        Vector2 unit = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float point = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, start + unit * BeamLength, 22f, ref point);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        BigTrashicken big = Boss;
        if (big == null) return false;

        Texture2D star = TextureAssets.Projectile[Type].Value;
        Vector2 mouth = Projectile.Center - Main.screenPosition;

        if (big.LaserTimer < BigTrashicken.LaserChargeTime)
            DrawCharge(star, mouth, big);
        else
            DrawBeam(star, mouth);

        return false;
    }

    private void DrawCharge(Texture2D star, Vector2 mouth, BigTrashicken big)
    {
        float factor = MathHelper.Clamp(big.LaserTimer / (float)BigTrashicken.LaserChargeTime, 0f, 1f);
        float spin = Main.GlobalTimeWrappedHourly * 6f;

        for (int i = 0; i < 4; i++)
        {
            float angle = spin + i * MathHelper.PiOver2;
            float radius = 30f * (1f - factor);
            DrawStar(star, mouth + angle.ToRotationVector2() * radius, angle, Vector2.One * (0.22f + factor * 0.22f), 0.4f + factor * 0.6f);
        }

        float pulse = 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * 30f) * 0.15f;
        DrawStar(star, mouth, spin * 0.5f, Vector2.One * ((0.3f + factor * 1.0f) * pulse), 0.5f + factor * 0.5f);
    }

    private void DrawBeam(Texture2D star, Vector2 mouth)
    {
        float length = BeamLength;
        if (length <= 1f) return;

        _midAsset ??= ModContent.Request<Texture2D>(Folder + "BigTrashickenLaserMid", AssetRequestMode.ImmediateLoad);
        _endAsset ??= ModContent.Request<Texture2D>(Folder + "BigTrashickenLaserEnd", AssetRequestMode.ImmediateLoad);
        Texture2D mid = _midAsset.Value;
        Texture2D end = _endAsset.Value;

        Vector2 unit = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        // 中段贴图是竖直的（高度方向 = 光束方向），所以旋转要减 90 度
        float rotation = unit.ToRotation() - MathHelper.PiOver2;
        float flicker = 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * 40f) * 0.1f;

        // tModLoader 1.4.4 是预乘管线：A=0 的颜色按 RGB 加法叠加，因子只压亮度。
        // 所以三层都要压暗，否则加法叠满直接爆成白色。芯从嘴边白热渐变到远端橙黄。
        DrawTiled(mid, mouth, unit, rotation, length, new Vector2(1.6f * flicker, 1f),
            new Color(110, 60, 30, 0), new Color(60, 32, 16, 0));
        DrawTiled(mid, mouth, unit, rotation, length, new Vector2(1.1f * flicker, 1f),
            new Color(255, 150, 55, 0) * flicker, new Color(205, 95, 30, 0));
        DrawTiled(mid, mouth, unit, rotation, length, new Vector2(0.6f, 1f),
            new Color(255, 250, 235, 0), new Color(255, 195, 85, 0));

        // 终点光斑
        Vector2 tip = mouth + unit * length;
        Main.EntitySpriteDraw(end, tip, null, new Color(255, 205, 105, 0), 0f, end.Size() / 2f, new Vector2(1.6f * flicker), SpriteEffects.None, 0f);

        // 嘴部星芒
        DrawStar(star, mouth, unit.ToRotation(), new Vector2(1.0f, 1.3f) * flicker, 1f);
    }

    private static void DrawTiled(Texture2D tex, Vector2 start, Vector2 unit, float rotation, float length, Vector2 scale, Color startColor, Color? endColor = null)
    {
        // 原点放在贴图顶边中点，段与段首尾相接；最后一段按剩余长度裁剪
        Vector2 origin = new(tex.Width / 2f, 0f);
        float step = tex.Height * scale.Y;
        bool gradient = endColor.HasValue;
        for (float travelled = 0f; travelled < length; travelled += step)
        {
            float remain = length - travelled;
            int height = remain >= step ? tex.Height : Math.Max(1, (int)(remain / scale.Y));
            Rectangle source = new(0, 0, tex.Width, height);
            // 沿长度从 startColor 渐变到 endColor，嘴边白热、远端偏橙
            Color color = gradient
                ? Color.Lerp(startColor, endColor.Value, travelled / length)
                : startColor;
            Main.EntitySpriteDraw(tex, start + unit * travelled, source, color, rotation, origin, scale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawStar(Texture2D texture, Vector2 position, float rotation, Vector2 scale, float alpha)
    {
        Main.EntitySpriteDraw(texture, position, null, Color.White with { A = 0 } * alpha, rotation, new Vector2(27f), scale, SpriteEffects.None, 0f);
    }
}
