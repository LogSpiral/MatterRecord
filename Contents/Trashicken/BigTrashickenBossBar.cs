using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 大垃鸡的 Boss 血条。用默认样式，图标只取贴图第一帧（共 11 帧，默认会画整张贴图导致拉伸）。
/// 不覆盖 <see cref="ModBossBar.ModifyInfo"/> → 走单段 NPC 默认逻辑（按 <see cref="NPC.life"/> 填充进度），不需要写多段判定。
/// 在 <see cref="BigTrashicken.SetDefaults"/> 里用 <c>NPC.BossBar = ModContent.GetInstance&lt;BigTrashickenBossBar&gt;();</c> 赋上即可。
/// </summary>
public class BigTrashickenBossBar : ModBossBar
{
    public override Asset<Texture2D> GetIconTexture(ref Rectangle? iconFrame)
    {
        Asset<Texture2D> tex = TextureAssets.Npc[ModContent.NPCType<BigTrashicken>()];
        int frameCount = Main.npcFrameCount[ModContent.NPCType<BigTrashicken>()];
        int frameHeight = tex.Height() / frameCount;
        iconFrame = new Rectangle(0, 0, tex.Width(), frameHeight);
        return tex;
    }
}
