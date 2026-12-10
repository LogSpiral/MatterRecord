using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 大垃鸡的出场动画：垃鸡吃到阈值后先原地「进化」——冻住、闪烁、从小垃鸡大小放大到
/// <see cref="BigTrashicken.DrawScale"/> 倍，动画结束才真正换成大垃鸡。
/// <para>进度存在 <c>NPC.ai[3]</c>（原版 SyncNPC 会带），各端跑同一份倒计时，只有决策端结算生成。</para>
/// </summary>
public partial class Trashicken
{
    /// <summary>贴图每帧底部透明留白（帧高 36，脚底在 y=32）。</summary>
    private const int FeetPadding = 4;

    /// <summary>进化动画总时长（帧，2.5 秒）。</summary>
    public const int EvolveDuration = 150;

    /// <summary>正在播进化动画。</summary>
    private bool Evolving => NPC.ai[3] > 0;

    /// <summary>开始进化动画（仅决策端）。</summary>
    private void StartEvolve()
    {
        if (!Authority || Evolving)
            return;

        NPC.ai[3] = EvolveDuration;
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = true;
        NPC.netUpdate = true;
    }

    /// <summary>进化动画每帧：冻住不动、撒金光、上报相机目标；结束那一帧交给决策端生成大垃鸡。</summary>
    private void UpdateEvolution()
    {
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = true;

        TrashickenWorld.EvolveActive = true;
        TrashickenWorld.EvolveCenter = NPC.Center;

        if (Main.rand.NextBool(2))
        {
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, -1.5f, Scale: 1.1f);
            dust.noGravity = true;
            dust.velocity = Main.rand.NextVector2Unit() * Main.rand.NextFloat(1f, 3f);
        }

        NPC.ai[3]--;
        if (NPC.ai[3] > 0)
            return;

        TrashickenWorld.EvolveActive = false;

        if (Authority)
            FinishEvolve();
    }

    /// <summary>动画结束：生成大垃鸡并移除自己（仅决策端）。</summary>
    private void FinishEvolve()
    {
        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Bottom.Y, ModContent.NPCType<BigTrashicken>());
        if (index >= Main.maxNPCs)
        {
            // 生成失败：至少把免疫还回去，别让这只垃鸡永远打不死
            NPC.dontTakeDamage = false;
            return;
        }

        // NewNPC 已按“X 居中、脚底落在 Y”放好，不需要再调位置；
        // 但 NewNPC 不会自动同步，联机时必须显式发一次，否则客户端看不到大垃鸡。
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);

        // 同一帧里后续的垃鸡必须立刻看到“大垃鸡存在”，否则仍算友好，会被它的接触伤害打死
        TrashickenWorld.InvalidateBigActive();

        TrashickenEffectPacket.Play(TrashickenEffectKind.Split, NPC.Center);
        NPC.active = false;
        NPC.netUpdate = true;
    }

    /// <summary>进化动画期间自己画：原地放大 + 白色闪烁，替代普通绘制。</summary>
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color lightColor)
    {
        if (!Evolving)
            return true;

        float progress = 1f - NPC.ai[3] / (float)EvolveDuration;
        float grow = MathHelper.SmoothStep(1f, BigTrashicken.DrawScale, progress);

        int elapsed = EvolveDuration - (int)NPC.ai[3];
        float flash = (MathF.Sin(elapsed * .55f) + 1f) * .5f;
        Color color = Color.Lerp(lightColor, Color.White, flash * .85f) * (0.55f + flash * 0.45f);

        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame;
        // 每帧底部有 FeetPadding 行透明留白：锚点放到脚底那条线，放大时脚才不会离地
        Vector2 origin = new(frame.Width * .5f, frame.Height - FeetPadding);
        Vector2 feet = new(NPC.Center.X, NPC.Top.Y + frame.Height - FeetPadding);
        Vector2 position = feet - screenPos + new Vector2(0f, NPC.gfxOffY);

        Main.EntitySpriteDraw(texture, position, frame, color, 0f, origin, grow,
            NPC.spriteDirection < 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);

        return false;
    }
}
