using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.Localization;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 向 Boss Checklist 注册大垃鸡（参考 ExampleMod 的 ModIntegrationsSystem 写法）。
/// <para>EntryName 不传时 BossChecklist 会退回 NPC 的 DisplayName（大垃鸡）；
/// SpawnInfo 用 <c>Mods.MatterRecord.NPCs.BigTrashicken.BossChecklistIntegration.SpawnInfo</c>。</para>
/// <para>本体贴图只有 36x36、靠 4 倍缩放画成 Boss，所以立绘要自己缩放；头像走 [AutoloadBossHead]。</para>
/// </summary>
public class TrashickenBossChecklist : ModSystem
{
    private const string FightTexture = "MatterRecord/Contents/Trashicken/TrashickenFight";

    public override void PostSetupContent()
    {
        if (!ModLoader.TryGetMod("BossChecklist", out Mod bossChecklist))
            return;

        // LogBoss 的字典参数从 1.6 开始才有，旧版直接跳过
        if (bossChecklist.Version < new Version(1, 6))
            return;

        bossChecklist.Call(
            "LogBoss",
            Mod,
            "BigTrashicken",              // 内部名：一旦定下不要改，别的模组会按它提交数据
            0.3f,                          // 进度权重，0 = 开局，1 = 月总
            (Func<bool>)(() => TrashickenWorld.BigTrashickenDefeated),
            ModContent.NPCType<BigTrashicken>(),
            new Dictionary<string, object>
            {
                ["spawnInfo"] = (Func<LocalizedText>)(() => Language.GetText(
                    "Mods.MatterRecord.NPCs.BigTrashicken.BossChecklistIntegration.SpawnInfo")),
                // 默认立绘是 NPC 贴图按 1:1 画，这里只有 36x36，得自己放大到立绘框
                ["customPortrait"] = (Action<SpriteBatch, Rectangle, Color>)((spriteBatch, rect, color) =>
                {
                    Texture2D texture = ModContent.Request<Texture2D>(FightTexture).Value;
                    Rectangle frame = new(0, 0, texture.Width, texture.Height / 2); // 只用 frame 0（吃东西那张）
                    float scale = MathF.Min(rect.Width / (float)frame.Width, rect.Height / (float)frame.Height) * 0.4f;
                    Vector2 origin = new(frame.Width * .5f, frame.Height * .5f);
                    Vector2 center = new(rect.X + rect.Width * .5f, rect.Y + rect.Height * .5f);
                    spriteBatch.Draw(texture, center, frame, color, 0f, origin, scale, SpriteEffects.None, 0f);
                })
            });
    }
}
