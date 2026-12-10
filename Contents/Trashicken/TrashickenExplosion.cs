using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 垃鸡自爆的正方形爆炸弹幕：出生时很小，每帧线性放大到最大爆炸范围，然后消失。
/// <para>伤害走标准弹幕流程（受防御、iframes 影响），不再用 StrikeNPC 真伤。</para>
/// <para>friendly = 命中敌怪（同一阵营的垃鸡/大垃鸡用 CanHitNPC 排除）；hostile 由 ai[2] 控制，自爆形态才伤玩家。</para>
/// <para>ai[0] = 最大边长（像素），ai[1] = 1 表示来自沙滩球分支（可伤大垃鸡），ai[2] = 1 表示伤玩家。localAI[0] = 已放大帧数（不同步，各端自增）。</para>
/// </summary>
public class TrashickenExplosion : ModProjectile
{
    private const int StartSize = 20;
    private const int GrowDuration = 10; // 约 0.17 秒放大完成

    // 贴图复用垃鸡，PreDraw 自己画方块所以实际不会画这张图
    public override string Texture => "MatterRecord/Contents/Trashicken/Trashicken";

    private int MaxSize => Projectile.ai[0] > 0f ? (int)Projectile.ai[0] : StartSize;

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
        Projectile.friendly = true;   // 命中敌怪
        Projectile.hostile = false;   // 默认不伤玩家，自爆形态由 ai[2] 在 AI 里打开
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = GrowDuration;
        // 每个敌怪只被炸一次，避免放大期间多帧重复伤害
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        // ai[2] 经同步过来：1 = 自爆形态，伤玩家
        Projectile.hostile = Projectile.ai[2] == 1f;

        Elapsed++;
        float progress = MathHelper.Clamp(Elapsed / GrowDuration, 0f, 1f);

        // 线性放大边长，保持中心不动
        Vector2 center = Projectile.Center;
        int size = (int)MathHelper.Lerp(StartSize, MaxSize, progress);
        Projectile.width = size;
        Projectile.height = size;
        Projectile.Center = center;

        // 爆烟粒子，跟着方块长大铺开
        if (Main.rand.NextBool(2))
        {
            Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Smoke, Scale: 1.4f);
            d.noGravity = true;
            d.color = new Color(255, 180, 90);
        }
    }

    // 同一阵营不炸：普通垃鸡永远不伤同类。
    // 大垃鸡：只有沙滩球分支（ai[1]==1，被击杀延迟爆炸）才能伤到——让玩家可以把炸鸡当炮弹推向大垃鸡。
    // 自爆分支（ai[1]==0）不伤大垃鸡，保留原"同一阵营"设定。
    public override bool? CanHitNPC(NPC target)
    {
        if (target.type == ModContent.NPCType<Trashicken>()) return false;
        if (target.type == ModContent.NPCType<BigTrashicken>())
            return Projectile.ai[1] == 1f ? null : false;
        return null;
    }

    // 原版对 hostile 弹幕击中玩家自动乘 EnemyDamageMultiplier×2（经典×2/专家×4/大师×6），
    // 这里除回去，让各难度对玩家伤害一致 = 弹幕 damage 值（lifeMax×6）。
    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        modifiers.FinalDamage /= Main.GameModeInfo.EnemyDamageMultiplier * 2f;
    }

    // 沙滩球分支（ai[1]==1，被击杀延迟爆炸）对大垃鸡造成 3 倍伤害且完全无视防御：
    // 鼓励玩家把炸鸡推向大垃鸡当炮弹用。
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (target.type == ModContent.NPCType<BigTrashicken>() && Projectile.ai[1] == 1f)
        {
            modifiers.FinalDamage *= 3f;
            // 1f = 完全无视防御（tML 的 ScalingArmorPenetration 语义）
            modifiers.ScalingArmorPenetration += 1f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // 不画方块本体，只靠 AI 里生成的爆烟粒子作为视觉标记
        return false;
    }
}
