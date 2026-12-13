using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using System;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using Terraria.UI.Chat;

namespace MatterRecord.Contents.EternalWine;

public class EternalWinePlayer : ModPlayer
{
    private float _lifeDebt;
    private float _lifeDebtMax;


    public void SetLifeDebt(float debt, float maxDebt)
    {
        _lifeDebt = debt;
        _lifeDebtMax = maxDebt;
    }

    public override void SaveData(TagCompound tag)
    {
        tag["Debt"] = _lifeDebt;
        tag["MaxDebt"] = _lifeDebtMax;
        base.SaveData(tag);
    }

    public override void LoadData(TagCompound tag)
    {
        _lifeDebt = tag.Get<float>("Debt");
        _lifeDebtMax = tag.Get<float>("MaxDebt");
        base.LoadData(tag);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        EternalWineSync.Get(Player.whoAmI, _lifeDebt, _lifeDebtMax).Send(toWho, fromWho);
    }

    public override void Load()
    {
        IL_Player.UpdateLifeRegen += LifeDebtPaying;
        base.Load();
    }

    public override void Unload()
    {
        IL_Player.UpdateLifeRegen -= LifeDebtPaying;

        base.Unload();
    }

    /// <summary>
    /// 「生命债」的偿还：本来要回血的那 120 点再生计数，改成扣 1 点债。
    /// <para>
    /// 注入点选在 <c>this.lifeRegenCount += this.lifeRegen;</c> 的 <c>stfld</c> 之后，
    /// 不再用原来「数第三个 <c>ldc.i4 120</c>、往前退一条」的定位。后者依赖 120
    /// 前面紧挨着 <c>ldarg0</c>，一旦别的 mod 也 IL hook 这个方法就会错位——
    /// 比如明日方舟的 <c>RecoverySuppressionSystem</c> 会往 <c>ldc.i4 120</c> 前面插
    /// <c>ldarg0; call</c>，结果委托执行时栈顶不是 <c>Player</c> 而是 <c>lifeRegenCount</c>，
    /// <c>plr</c> 就成了 null / 垃圾引用。异常被 <c>Main.DoUpdateInWorld</c> 的
    /// try/catch 吞掉后，<c>Player.Update</c> 从 <c>UpdateLifeRegen</c> 处中断，
    /// 玩家就表现为完全无法行动。
    /// </para>
    /// <para>
    /// 注意 <c>EmitLdarg0</c> 必须在 <c>EmitDelegate</c> 之前：调用约定要求参数先压栈，
    /// 顺序反了会把栈上的计数当成 Player 传进去。
    /// </para>
    /// </summary>
    private void LifeDebtPaying(ILContext il)
    {
        var instrs = il.Body.Instructions;

        // 回血循环的条件是 `lifeRegenCount >= 120`，它用的 `ldc.i4 120`
        // 在方法里排第三个（前两个分别在 starving 和 `-= 120` 里）。
        int idx120 = -1;
        int seen = 0;
        for (int i = 0; i < instrs.Count; i++)
        {
            if (!instrs[i].MatchLdcI4(120))
                continue;

            if (++seen == 3)
            {
                idx120 = i;
                break;
            }
        }

        if (idx120 < 0)
            return;

        // 从 120 往前找最近的 `ldfld lifeRegenCount`，把委托插在它前面。
        // 必须插在 ldfld 之前，委托扣的是字段，紧随其后的 ldfld 才读得到扣后的值。
        // 原来的写法只往前退一条：没有别的 mod 时 120 前面就是 ldfld，没问题；
        // 明日方舟在 120 前面插了 `ldarg0; call`，注入点就落到 ldfld 之后了——
        // 字段虽然扣了，可栈上压着的还是扣之前的旧计数，后面的比较用的正是这个旧值，
        // 于是回血照常，生命停滞看起来就没生效。
        int idxLdfld = -1;
        for (int i = idx120 - 1; i >= 0; i--)
        {
            if (instrs[i].MatchLdfld<Player>(nameof(Player.lifeRegenCount)))
            {
                idxLdfld = i;
                break;
            }
        }

        if (idxLdfld < 0)
            return;

        ILCursor cursor = new(il);
        cursor.Index = idxLdfld;

        // 先压参数、再调委托，plr 永远是我们压进去的 this
        cursor.EmitLdarg0();
        cursor.EmitDelegate<Action<Player>>(plr =>
        {
            if (!plr.TryGetModPlayer<EternalWinePlayer>(out var mplr))
                return;

            while (mplr._lifeDebt > 0 && plr.lifeRegenCount >= 120)
            {
                plr.lifeRegenCount -= 120;
                mplr._lifeDebt--;
            }
        });
    }

    public override void ResetEffects()
    {
        if (_lifeDebt <= 0 && _lifeDebtMax != -1)
        {
            _lifeDebt = _lifeDebtMax = -1;
            SoundEngine.PlaySound(SoundID.Item4, Player.Center);
        }
        if (_lifeDebt > 0)
            Player.AddBuff(ModContent.BuffType<LifeRegenStagnant>(), 2);
        base.ResetEffects();
    }

    public override void UpdateDead()
    {
        _lifeDebt = _lifeDebtMax = -1;
        base.UpdateDead();
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (_lifeDebtMax > 0 && Main.myPlayer == Player.whoAmI && !Player.DeadOrGhost)
        {
            Vector2 cen = Player.Center + Player.gfxOffY * Vector2.UnitY - Main.screenPosition - new Vector2(16, Player.gravDir > 0 ? 128 : -96);
            var direction = Player.gravDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
            //var direction = SpriteEffects.None;
            // ignorePlayerRotation：这两个 UI 是屏幕空间的，玩家翻跟头时不该跟着转
            drawInfo.DrawDataCache.Add(
                new DrawData(
                    ModAsset.LifeRegenStagnant_Recover.Value,
                    cen,
                    null,
                    Color.White,
                    0,
                    new Vector2(),
                    1f,
                    direction)
                {
                    ignorePlayerRotation = true
                });

            drawInfo.DrawDataCache.Add(
                new DrawData(
                    ModAsset.LifeRegenStagnant.Value,
                    cen + (Player.gravDir < 0 ? Vector2.UnitY * (int)(32 - 32f * _lifeDebt / _lifeDebtMax) : Vector2.Zero),
                    new Rectangle(0, 0, 32, (int)(32f * _lifeDebt / _lifeDebtMax)),
                    Color.White,
                    0,
                    new Vector2(),
                    1f,
                    direction)
                {
                    ignorePlayerRotation = true
                });
            string text = $"{Language.GetTextValue("Mods.MatterRecord.Items.EternalWine.LifeDebt")}{_lifeDebt}/{_lifeDebtMax}";
            var state = Main.graphics.GraphicsDevice.RasterizerState;
            Main.graphics.GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            ChatManager.DrawColorCodedStringWithShadow(
                Main.spriteBatch,
                FontAssets.MouseText.Value,
                text,
                cen + new Vector2(16, Player.gravDir < 0 ? -16 : 48),
                Color.White,
                Color.Black,
                0,
                FontAssets.MouseText.Value.MeasureString(text) * .5f,
                new Vector2(1, Player.gravDir));
            Main.graphics.GraphicsDevice.RasterizerState = state;
        }
        base.ModifyDrawInfo(ref drawInfo);
    }
}
