using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 垃鸡被击杀（非自爆）时生成的"爆炸鸡"弹幕：有重力、落地弹跳、滚动减速，
/// 存在 6 秒后在自身位置生成 <see cref="TrashickenExplosion"/>（有伤害的爆炸弹幕）。
/// <para>friendly=true 让玩家能用近战武器推动它（像沙滩球一样），但 CanHitNPC=false 不碰任何 NPC、damage=0 不造成伤害。</para>
/// <para>tileCollide=false——自己用 Collision.TileCollision 处理碰撞和弹跳，不依赖 vanilla 的碰撞处理（避免 vanilla 对特定 aiStyle 碰撞后缩短 timeLeft 的隐式 Kill 机制）。</para>
/// <para>ai[0] = 爆炸最大边长，ai[1] = 1（标记此爆炸来自沙滩球分支，可伤大垃鸡），ai[2] = 1 表示伤玩家。damage 存爆炸伤害值（vanilla 同步），Kill 时读出传给爆炸弹幕。</para>
/// <para>寿命由 localAI[1] 计数器控制（各端独立计数、帧数一致），不依赖 vanilla timeLeft。贴图复用垃鸡第一帧带旋转。</para>
/// </summary>
public class TrashickenBeachBall : ModProjectile
{
    private const float Gravity = 0.4f;        // vanilla 标准重力
    private const float MaxFallSpeed = 16f;
    private const float BounceFactor = 0.65f;  // 每次弹跳保留下落速度的比例（越低衰减越快）
    private const float MinBounceSpeed = 3f;   // 下落速度低于此值就不弹了，改为在地上滚动（避免微弹卡顿）
    private const int LifeFrames = 240;        // 6 秒（60fps）
    private const int FlickerFrames = 60;      // 最后 1 秒闪烁提示
    private const int PlayerBounceCooldown = 10; // 玩家碰撞后冷却帧数，防止一帧内反复推动

    public override string Texture => "MatterRecord/Contents/Trashicken/Trashicken";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 30;
        Projectile.height = 30;
        Projectile.friendly = true;   // 让玩家能用近战武器推动（像沙滩球）
        Projectile.hostile = false;   // 不伤玩家
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;       // 不用任何 vanilla aiStyle，避免碰撞后缩短 timeLeft 的隐式 Kill
        Projectile.tileCollide = false; // 自己处理碰撞，不依赖 vanilla 碰撞处理
        Projectile.ignoreWater = true;
        // damage 由 OnKill 传入（存爆炸伤害值），但 CanHitNPC=false 所以不会对 NPC 造成伤害
        // timeLeft 保持低值，每帧在 AI 里重置，防止 vanilla timeLeft 机制干扰
        Projectile.timeLeft = 5;
    }

    public override bool ShouldUpdatePosition() => true;

    // friendly=true 但不碰任何 NPC（damage 虽然非零，但这里显式拒绝碰撞）
    public override bool? CanHitNPC(NPC target) => false;

    public override void AI()
    {
        // ===== 自计时：localAI[1] 各端独立计数，帧数一致结果一致 =====
        Projectile.localAI[1]++;
        if (Projectile.localAI[1] >= LifeFrames)
        {
            Projectile.Kill();
            return;
        }

        // 保持 timeLeft 低值，防止 vanilla 的 timeLeft 机制干扰
        Projectile.timeLeft = 5;

        // ===== 玩家碰撞推动（抄 vanilla aiStyle==32 的逻辑，Projectile.cs:20847-20888） =====
        // vanilla 只在 aiStyle==32 时检测玩家碰撞并推动弹幕，我们用 aiStyle=-1 所以自己实现。
        // localAI[2] = 碰撞冷却（各端自算），>0 时跳过检测，避免一帧内反复推动
        if (Projectile.localAI[2] > 0f)
            Projectile.localAI[2]--;

        if (Projectile.localAI[2] <= 0f)
        {
            Rectangle myHitbox = new Rectangle((int)Projectile.position.X, (int)Projectile.position.Y,
                Projectile.width, Projectile.height);

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player player = Main.player[p];
                if (!player.active || player.dead)
                    continue;

                if (!myHitbox.Intersects(player.Hitbox))
                    continue;

                // 碰撞了：照抄 vanilla 沙滩球的速度公式
                Projectile.velocity.Y = -4.5f;
                if (Projectile.velocity.X > 2f)
                    Projectile.velocity.X = 2f;
                if (Projectile.velocity.X < -2f)
                    Projectile.velocity.X = -2f;

                // 玩家方向 + 玩家速度传递
                Projectile.velocity.X = (Projectile.velocity.X + player.direction * 1.75f) / 2f;
                Projectile.velocity.X += player.velocity.X * 3f;
                Projectile.velocity.Y += player.velocity.Y;

                // 限制最终水平速度
                if (Projectile.velocity.X > 8f)
                    Projectile.velocity.X = 8f;
                if (Projectile.velocity.X < -8f)
                    Projectile.velocity.X = -8f;

                Projectile.netUpdate = true;
                Projectile.localAI[2] = PlayerBounceCooldown;  // 冷却，防止连续触发
                break;
            }
        }

        // ===== 物理：重力 + 水平摩擦 =====
        Projectile.velocity.Y += Gravity;
        if (Projectile.velocity.Y > MaxFallSpeed)
            Projectile.velocity.Y = MaxFallSpeed;

        Projectile.velocity.X *= 0.985f;  // 水平摩擦（衰减慢，滚得更远）

        // 旋转跟随滚动方向
        Projectile.rotation += Projectile.velocity.X * 0.06f;

        // ===== 碰撞：自己用 Collision.TileCollision 处理（不依赖 vanilla tileCollide） =====
        // 存碰撞前的 velocity.Y，用于检测撞地
        float velYBefore = Projectile.velocity.Y;
        float velXBefore = Projectile.velocity.X;

        // TileCollision 会把碰撞方向的速度归零（撞墙 X=0，撞地 Y=0），并处理斜坡
        Projectile.velocity = Collision.TileCollision(
            Projectile.position, Projectile.velocity, Projectile.width, Projectile.height, true, true, 1);

        // 撞地检测：碰撞前在下落（velYBefore > 0），碰撞后 Y 速度被归零 → 按衰减弹跳
        if (velYBefore > 0f && Projectile.velocity.Y == 0f)
        {
            float bounceVel = velYBefore * BounceFactor;
            if (bounceVel >= MinBounceSpeed)
            {
                // 还够高：衰减弹跳（第一次弹得高，之后越来越低）
                Projectile.velocity.Y = -bounceVel;

                // 落地溅起尘土（弹得越高尘土越多）
                int dustCount = (int)Math.Clamp(bounceVel * 0.5f, 2f, 6f);
                for (int i = 0; i < dustCount; i++)
                {
                    Dust d = Dust.NewDustDirect(Projectile.BottomLeft, Projectile.width, 4, DustID.Dirt);
                    d.velocity.X = Main.rand.NextFloat(-2f, 2f);
                    d.velocity.Y = -Main.rand.NextFloat(1f, 3f);
                }
            }
            // else: 速度太低不弹了，velocity.Y 保持 0，球在地上滚动直到时间到
        }

        // 撞墙：碰撞前有水平速度，碰撞后 X 速度被归零 → 反向弹一点（让弹幕不会卡在墙边）
        if (Math.Abs(velXBefore) > 0.5f && Projectile.velocity.X == 0f)
        {
            Projectile.velocity.X = -velXBefore * 0.3f;
        }
    }

    /// <summary>4 秒到了：在自身位置生成爆炸弹幕 + 播放爆炸效果。ai[1]=1 标记此爆炸来自沙滩球分支，可伤大垃鸡。</summary>
    public override void Kill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        int damage = Projectile.damage;
        int maxSize = (int)Projectile.ai[0];
        bool kamikaze = Projectile.ai[2] == 1f;

        int index = Projectile.NewProjectile(Projectile.GetSource_Death(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<TrashickenExplosion>(), damage, 8f, Main.myPlayer, maxSize, 1f, kamikaze ? 1f : 0f);

        if (index >= 0 && index < Main.maxProjectiles && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, number: index);

        TrashickenEffectPacket.Play(TrashickenEffectKind.Explosion, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // 画垃鸡贴图第一帧（站立帧），带旋转——像一只死鸡在地上滚
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        int frameCount = Main.npcFrameCount[ModContent.NPCType<Trashicken>()]; // 11
        int frameHeight = tex.Height / frameCount;
        Rectangle source = new(0, 0, tex.Width, frameHeight);
        Vector2 origin = source.Size() / 2f;

        // 快爆炸时闪烁，提示玩家要炸了（基于自计时计数器）
        float remaining = LifeFrames - Projectile.localAI[1];
        Color color = lightColor;
        if (remaining < FlickerFrames)
            color *= (int)remaining % 6 < 3 ? 0.4f : 1f;

        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, source,
            Projectile.GetAlpha(color), Projectile.rotation, origin, 1f, SpriteEffects.None, 0f);
        return false;
    }
}
