using Microsoft.Xna.Framework;
using System;

namespace MatterRecord.Contents.DonQuijoteDeLaMancha;

/// <summary>
/// 投掷中的长枪的判定弹幕：没有伤害、不绘制，只提供一个跟着枪身走的碰撞箱，
/// 让翻滚踢的判定弹幕去撞它。
/// <para>只在长枪收枪阶段存在，由 <see cref="DonQuijoteDeLaManchaProj"/> 的投掷动作在 owner 端生成，
/// 随后同步给其它端；之后每帧自己从 owner 的手持弹幕里读枪的位置，不需要再发包。</para>
/// </summary>
public class DonQuijoteSpearProbe : ModProjectile
{
    /// <summary>判定箱边长，以枪身位置为中心的正方形。</summary>
    private const int HitboxSize = 96;

    // 借用长枪自己的贴图占位（原版路径在不同 tML 版本下会变，不如直接引用本模组资源），实际不绘制
    public override string Texture => "MatterRecord/Contents/DonQuijoteDeLaMancha/DonQuijoteDeLaManchaProj";

    public override void SetDefaults()
    {
        Projectile.width = HitboxSize;
        Projectile.height = HitboxSize;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.damage = 0;
        Projectile.knockBack = 0;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.alpha = 255;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
    }

    public override bool PreDraw(ref Color lightColor) => false;

    public override bool ShouldUpdatePosition() => false;

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        // 一次投掷只留一个判定弹幕，避免重投时叠出来
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile other = Main.projectile[i];
            if (!other.active || ReferenceEquals(other, Projectile)) continue;
            if (other.type != Projectile.type || other.owner != Projectile.owner) continue;
            other.Kill();
        }
        base.OnSpawn(source);
    }

    /// <summary>
    /// 找该玩家当前手持的堂吉诃德弹幕（按类型扫描，不读 <see cref="Player.heldProj"/>）。
    /// <para><see cref="Player.heldProj"/> 每帧在 <see cref="Player.Update"/> 开头就被重置成 -1，
    /// 只有手持弹幕自己的 AI 跑完才重新赋值；而弹幕按数组下标顺序更新，
    /// 判定弹幕拿的是空闲槽位、下标通常更小，会先于手持弹幕更新，于是每帧都读到 -1 然后自杀。</para>
    /// <para>同一个玩家同时只会有一个堂吉诃德手持弹幕（<c>MeleeSequenceItem.CanShoot</c> 保证），所以按类型找是唯一的。</para>
    /// </summary>
    internal static DonQuijoteDeLaManchaProj FindHeldSpear(int owner)
    {
        int type = ModContent.ProjectileType<DonQuijoteDeLaManchaProj>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != owner || p.type != type) continue;
            if (p.ModProjectile is DonQuijoteDeLaManchaProj spear) return spear;
        }
        return null;
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead)
        {
            Projectile.Kill();
            return;
        }

        DonQuijoteDeLaManchaProj spear = FindHeldSpear(Projectile.owner);
        if (spear == null || !spear.TryGetThrowingSpear(out Vector2 center))
        {
            Projectile.Kill();
            return;
        }

        // 判定箱就是枪身位置上的一个正方形
        Projectile.Center = center;
        Projectile.timeLeft = 2;
    }
}

/// <summary>
/// 玩家翻滚踢的判定弹幕：没有伤害、不绘制，就是钉在玩家中心的一个正方形判定箱，
/// 撞到 <see cref="DonQuijoteSpearProbe"/> 就让长枪再飞出去。
/// </summary>
public class DonQuijoteKickRoll : ModProjectile
{
    /// <summary>判定箱边长，以玩家中心为基准的正方形。</summary>
    private const int HitboxSize = 56;

    // 借用长枪自己的贴图占位（原版路径在不同 tML 版本下会变，不如直接引用本模组资源），实际不绘制
    public override string Texture => "MatterRecord/Contents/DonQuijoteDeLaMancha/DonQuijoteDeLaManchaProj";

    /// <summary>这一脚是否已经踢中过，避免同一脚结算多次。</summary>
    private bool _hit;

    public override void SetDefaults()
    {
        Projectile.width = HitboxSize;
        Projectile.height = HitboxSize;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.damage = 0;
        Projectile.knockBack = 0;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.alpha = 255;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DonQuijoteDeLaManchaProj.KickDurationTicks;
    }

    public override bool PreDraw(ref Color lightColor) => false;

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || Projectile.timeLeft <= 1)
        {
            Projectile.Kill();
            return;
        }

        // 判定箱就是玩家中心的一个正方形，跟着人走
        Projectile.Center = player.Center;

        // 判定只在 owner 端做，其它端的副本只是跟着同步
        if (_hit || Projectile.owner != Main.myPlayer) return;

        // 枪没了这一脚也不用判了
        DonQuijoteDeLaManchaProj spear = DonQuijoteSpearProbe.FindHeldSpear(Projectile.owner);
        if (spear == null)
        {
            Projectile.Kill();
            return;
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile probe = Main.projectile[i];
            if (!probe.active || probe.type != ModContent.ProjectileType<DonQuijoteSpearProbe>() || probe.owner != Projectile.owner)
                continue;
            if (!probe.Hitbox.Intersects(Projectile.Hitbox))
                continue;

            // 枪已经贴到身上了：玩家中心到枪身中心不到本判定箱边长的一半，这一脚踢不出去
            if (Vector2.Distance(Projectile.Center, probe.Center) < Projectile.width * .5f)
                return;

            _hit = true;
            spear.TryKickSpear(Projectile);
            break;
        }
    }
}
