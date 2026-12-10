using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 大垃鸡嘴里的钩爪：飞向大垃鸡当前要吃的垃圾，碰到就抓住，再拖回嘴里。
/// <para>目标不经弹幕 ai 槽传参，每帧直接读 <see cref="BigTrashicken.TargetItem"/>。</para>
/// <para>ai[0] = 大垃鸡索引，ai[1] = 状态（0 伸出 / 1 收回），ai[2] = 抓到的物品类型（0 表示空手）。</para>
/// <para>位置只由服务器/单人端推进并同步，客户端只负责画。</para>
/// </summary>
public class BigTrashickenHook : ModProjectile
{
    private const float FlySpeed = 6f;
    private const float RetractSpeed = 9f;
    private const float GrabDistance = 30f;
    private const float ReturnDistance = 40f;
    private const int MaxExtendTime = 110;
    private const string Folder = "MatterRecord/Contents/Trashicken/";

    private static Asset<Texture2D> _hookAsset;
    private static Asset<Texture2D> _chainAsset;

    private int BossIndex => (int)Projectile.ai[0];

    private int State
    {
        get => (int)Projectile.ai[1];
        set
        {
            Projectile.ai[1] = value;
            Projectile.netUpdate = true;
        }
    }

    /// <summary>抓到的物品类型，0 表示空手。</summary>
    private int Caught
    {
        get => (int)Projectile.ai[2];
        set
        {
            Projectile.ai[2] = value;
            Projectile.netUpdate = true;
        }
    }

    // 贴图：自定义的 BigTrashickenHook.png（钩头）与 BigTrashickenHookChain.png（链条段，沿方向平铺）

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void Unload()
    {
        _hookAsset = null;
        _chainAsset = null;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = 300;
        Projectile.netImportant = true;
    }

    public override bool ShouldUpdatePosition() => Main.netMode != NetmodeID.MultiplayerClient;

    public override void AI()
    {
        int owner = BossIndex;
        if (owner < 0 || owner >= Main.maxNPCs || !Main.npc[owner].active || Main.npc[owner].ModNPC is not BigTrashicken big)
        {
            Projectile.Kill();
            return;
        }

        // 客户端只吃服务器同步来的位置和状态
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Projectile.timeLeft = 300;

        // 大垃鸡转去放激光了，钩爪收掉
        if ((int)Main.npc[owner].ai[0] == BigTrashicken.StateLaser)
        {
            Projectile.Kill();
            return;
        }

        // 钩爪从腹部开口射出、收回也回到腹部
        Vector2 anchor = BigTrashicken.BellyPositionOf(Main.npc[owner]);

        if (State == 0)
        {
            int index = big.TargetItem;
            if (index >= 0 && index < Main.maxItems && TrashickenGarbage.IsValid(Main.item[index]))
            {
                Item item = Main.item[index];
                Vector2 to = item.Center - Projectile.Center;
                if (to.Length() < GrabDistance)
                {
                    Grab(item);
                    return;
                }

                Vector2 dir = to.SafeNormalize(Vector2.UnitX);
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, dir * FlySpeed, 0.2f);
            }
            else
            {
                // 目标没了，空手收回
                State = 1;
            }

            if (++Projectile.localAI[0] > MaxExtendTime)
                State = 1;
        }
        else
        {
            Vector2 to = anchor - Projectile.Center;
            if (to.Length() < ReturnDistance)
            {
                big.OnHookReturn(Caught > 0);
                Projectile.Kill();
                return;
            }

            Projectile.velocity = to.SafeNormalize(Vector2.UnitX) * RetractSpeed;
        }

        // 钩爪动得快，同步要密
        if (Main.GameUpdateCount % 2 == 0)
            Projectile.netUpdate = true;
    }

    private void Grab(Item item)
    {
        item.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncItem, number: item.whoAmI);

        Caught = item.type;
        State = 1;
        TrashickenEffectPacket.Play(TrashickenEffectKind.Eat, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        int owner = BossIndex;
        if (owner < 0 || owner >= Main.maxNPCs || !Main.npc[owner].active)
            return false;

        _hookAsset ??= ModContent.Request<Texture2D>(Folder + "BigTrashickenHook", AssetRequestMode.ImmediateLoad);
        _chainAsset ??= ModContent.Request<Texture2D>(Folder + "BigTrashickenHookChain", AssetRequestMode.ImmediateLoad);
        Texture2D hook = _hookAsset.Value;
        Texture2D chain = _chainAsset.Value;

        Vector2 anchor = BigTrashicken.BellyPositionOf(Main.npc[owner]) - Main.screenPosition;
        Vector2 tip = Projectile.Center - Main.screenPosition;

        Vector2 delta = tip - anchor;
        float length = delta.Length();
        Vector2 unit = delta.SafeNormalize(Vector2.UnitX);
        float rotation = unit.ToRotation();

        // 链条：贴图本身是横向的（宽度方向 = 链条方向），沿 anchor→tip 平铺
        Vector2 chainOrigin = new(0f, chain.Height / 2f);
        float step = chain.Width;
        for (float travelled = 0f; travelled < length; travelled += step)
        {
            Main.EntitySpriteDraw(chain, anchor + unit * travelled, null, lightColor, rotation, chainOrigin, 1f, SpriteEffects.None, 0f);
        }

        // 钩头：画在 tip，朝向与链条一致
        Main.EntitySpriteDraw(hook, tip, null, lightColor, rotation,
            new Vector2(hook.Width / 2f, hook.Height / 2f), 1f, SpriteEffects.None, 0f);

        // 拖回来的垃圾
        int caught = State == 1 ? Caught : 0;
        if (caught > 0 && caught < ItemID.Count)
        {
            Main.instance.LoadItem(caught);
            Texture2D itemTexture = TextureAssets.Item[caught].Value;
            Main.EntitySpriteDraw(itemTexture, tip, null, Color.White, 0f, itemTexture.Size() / 2f, 1f, SpriteEffects.None, 0f);
        }

        return false;
    }
}
