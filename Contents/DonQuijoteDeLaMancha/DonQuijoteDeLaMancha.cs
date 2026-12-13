using MatterRecord.Contents.DonQuijoteDeLaMancha.Core;
using MatterRecord.Contents.DonQuijoteDeLaMancha.Core.BuiltInGroups;
using MatterRecord.Contents.DonQuijoteDeLaMancha.Core.MeleeCore;
using MatterRecord.Contents.Recorder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ModLoader.Default;
using Terraria.UI;
using MatterRecord.Contents.Rarities;
using System.Collections.ObjectModel;
namespace MatterRecord.Contents.DonQuijoteDeLaMancha;



public class DonQuijoteDeLaMancha : MeleeSequenceItem<DonQuijoteDeLaManchaProj>, IRecordBookItem
{
    ItemRecords IRecordBookItem.RecordType => ItemRecords.DonQuijoteDeLaMancha;
    public static Dictionary<int, Vector2> WindmillPositions = new Dictionary<int, Vector2>();

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.width = 66;
        Item.height = 66;
        Item.rare = ModContent.RarityType<ImmutableQuest>();
        Item.UseSound = SoundID.Item71;
        Item.damage = 21;
        Item.useTime = 60;
        Item.useAnimation = 60;
        Item.knockBack = 4f;
        Item.value = 5;
        Item.useTurn = true;
        Item.shoot = ModContent.ProjectileType<DonQuijoteDeLaManchaProj>();
        Item.noUseGraphic = true;
        Item.noMelee = true;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.channel = true;
    }
    public override bool EnableRightClick => true;

    public override void AddRecipes()
    {
        this.RegisterBookRecipe(ItemID.EoCShield);
        base.AddRecipes();
    }
    public override bool AltFunctionUse(Player player)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        if (mplr.DashCoolDown <= 0)
            return true;

        if (mplr.StabTimeLeft > 0)
        {
            mplr.StabTimeLeft = 0;
            mplr.SendSyncAI();
            for (int n = 0; n < 30; n++)
            {
                Dust.NewDustPerfect(player.Center, DustID.Shadowflame, Main.rand.NextVector2Unit() * Main.rand.NextFloat(0, 16));
            }
            CombatText.NewText(player.Hitbox with { Y = player.Hitbox.Y + 64 }, Color.MediumPurple, this.GetLocalizedValue("CancelStabState"));
        }
        return false;
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        var definition = mplr.itemDefinition;
        var item = new Item(definition.Type);
        if (Item.TryGetPrefixStatMultipliersForItem(item.prefix, out var dmg, out _, out _, out _, out _, out _, out _))
            damage.Base = (int)((Math.Clamp(item.damage, 1, int.MaxValue) - 21) * dmg);
        else
            damage.Base = Math.Clamp(item.damage, 1, int.MaxValue) - 21;
        base.ModifyWeaponDamage(player, ref damage);
    }

    public override void ModifyWeaponKnockback(Player player, ref StatModifier knockback)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        var definition = mplr.itemDefinition;
        var item = new Item(definition.Type);
        if (item.knockBack == 0) return;
        knockback.Base = item.knockBack;
        base.ModifyWeaponKnockback(player, ref knockback);
    }

    public override void ModifyWeaponCrit(Player player, ref float crit)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        var definition = mplr.itemDefinition;
        var item = new Item(definition.Type);
        if (item.crit == 0) return;
        crit += item.crit * .01f - .04f;
        base.ModifyWeaponCrit(player, ref crit);
    }

    // 连击的尺寸加成走「近战武器大小」这一条路：
    // GetAdjustedItemScale 会带上这里的结果，武器绘制、挥砍判定、突刺光效都从同一个值里取，
    // 弹幕不再单独吃 Item.scale，避免重复计入与采样时机不一致
    public override void ModifyItemScale(Player player, ref float scale)
    {
        if (!DonQuijoteProgression.Tier5_ComboSystem)
            return;

        // 快捷栏里有堂吉诃德，连击加成就对任意近战武器生效（不只是堂吉诃德自己）；放背包其它格子视为关闭
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        if (!mplr.HasDonQuijoteInHotbar)
            return;

        scale *= mplr.ComboSizeMultiplier;
    }

    public override float UseTimeMultiplier(Player player)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        var definition = mplr.itemDefinition;
        var item = new Item(definition.Type);
        if (item.shoot != ProjectileID.None && item.noMelee && item.useTime > 0)
            return item.useTime / 60f;
        if (item.useAnimation == 0) return 1f;
        return item.useAnimation / 60f;
    }

    public override float UseAnimationMultiplier(Player player)
    {
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        var definition = mplr.itemDefinition;
        var item = new Item(definition.Type);
        if (item.shoot != ProjectileID.None && item.noMelee && item.useTime > 0)
            return item.useTime / 60f;
        if (item.useAnimation == 0) return 1f;
        return item.useAnimation / 60f;
    }

    public override void HoldItem(Player player)
    {
        player.aggro += 400;
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

        mplr.HoldingDonQuijote = true;

        base.HoldItem(player);
    }

    public static bool Active;

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (Active)
        {
            float factor = Main.GlobalTimeWrappedHourly % 1;
            spriteBatch.Draw(TextureAssets.Item[Type].Value, position, frame, Color.Red with { A = 0 } * (0.5f - MathF.Cos(factor * MathHelper.TwoPi) * 0.5f), 0, origin, scale * (1 + .5f * MathF.Pow(factor, 3)), 0, 0);
        }
        base.PostDrawInInventory(spriteBatch, position, frame, drawColor, itemColor, origin, scale);
    }

    public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
    {
        if (Active)
        {
            float factor = Main.GlobalTimeWrappedHourly % 1;
            spriteBatch.Draw(TextureAssets.Item[Type].Value, Item.Center - Main.screenPosition, null, Color.Red with { A = 0 } * (0.5f - MathF.Cos(factor * MathHelper.TwoPi) * 0.5f), rotation, new Vector2(33), scale * (1 + .5f * MathF.Pow(factor, 3)), 0, 0);
        }
    }

    public override bool CanRightClick()
    {
        return RecorderSystem.CheckUnlock(ItemRecords.DonQuijoteDeLaMancha);
    }

    public override bool ConsumeItem(Player player)
    {
        return false;
    }

    public override void RightClick(Player player)
    {
        Active = !Active;
        SoundEngine.PlaySound(SoundID.Item4);
        base.RightClick(player);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        // ---- 原有继承物品、速度、伤害等逻辑（保持不变） ----
        var index = tooltips.FindIndex(0, line => line.Name.StartsWith("Prefix"));
        if (index == -1)
            index = tooltips.FindIndex(0, line => line.Name == "JourneyResearch");
        var mplr = Main.LocalPlayer.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        if (mplr.itemDefinition.Type > 0)
        {
            var line = new TooltipLine(Mod, "targetItem", this.GetLocalizedValue("InheritedFrom") + $" {mplr.itemDefinition.DisplayName}[i:{mplr.itemDefinition.Type}]");
            if (index == -1)
                tooltips.Add(line);
            else
                tooltips.Insert(index, line);
            foreach (var tips in tooltips)
            {
                if (tips.Name == "Speed")
                {
                    int time = new Item(mplr.itemDefinition.Type).useAnimation;
                    string str = Lang.tip[time switch
                    {
                        <= 8 => 6,
                        <= 20 => 7,
                        <= 25 => 8,
                        <= 30 => 9,
                        <= 35 => 10,
                        <= 45 => 11,
                        <= 55 => 12,
                        _ => 13
                    }].Value;
                    tips.Text = str;
                    break;
                }
            }
        }
        else
        {
            var line = new TooltipLine(Mod, "FindItemPlz", this.GetLocalizedValue("FindItemHint"));
            if (index == -1)
                tooltips.Add(line);
            else
                tooltips.Insert(index, line);
        }
        float k = Main.mouseTextColor / 255f;
        k = .85f + .15f * k;
        var dmgTip = new TooltipLine(Mod, "Sheep", this.GetLocalizedValue("SheepDamage")) { OverrideColor = new Color(120, 190, 120, 255) * k };
        if (index == -1)
            tooltips.Add(dmgTip);
        else
            tooltips.Insert(index + 1, dmgTip);

        // ---- ★ 连击提示与连击加成列表：同属主 tip 区域 ----
        // 仅在连击系统解锁时显示
        if (DonQuijoteProgression.Tier5_ComboSystem)
        {
            bool shiftHeld = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
            if (shiftHeld)
            {
                // 按住 Shift：显示连击加成列表
                // 标题
                tooltips.Add(new TooltipLine(Mod, "ComboTitle", this.GetLocalizedValue("ComboTitle"))
                {
                    OverrideColor = Color.Cyan
                });

                // 各阈值效果（固定描述，不依赖当前连击数）
                tooltips.Add(new TooltipLine(Mod, "Combo5", this.GetLocalizedValue("Combo5"))
                {
                    OverrideColor = Color.LightGray
                });
                tooltips.Add(new TooltipLine(Mod, "Combo10", this.GetLocalizedValue("Combo10"))
                {
                    OverrideColor = Color.LightGray
                });
                tooltips.Add(new TooltipLine(Mod, "Combo15", this.GetLocalizedValue("Combo15"))
                {
                    OverrideColor = Color.LightGray
                });
                tooltips.Add(new TooltipLine(Mod, "Combo20", this.GetLocalizedValue("Combo20"))
                {
                    OverrideColor = Color.LightGray
                });
            }
            else
            {
                // 未按住 Shift：连击查看提示放在主 tip（与连击加成列表同区）
                tooltips.Add(new TooltipLine(Mod, "ComboHint", this.GetLocalizedValue("ComboHint"))
                {
                    OverrideColor = Color.Gray
                });
            }
        }

        base.ModifyTooltips(tooltips);
    }

    // ---- 独立 Shift 提示（完全参照蝇王 PreDrawTooltip 实现） ----
    public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        if (!this.IsRecordUnlocked)
            return true;

        bool shiftHeld = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);

        var extraLines = new List<TooltipLine>();

        if (!shiftHeld)
        {
            // 未按住 Shift：只添加强化进度查看提示（连击提示已移至 ModifyTooltips 主 tip）
            extraLines.Add(new TooltipLine(Mod, "ShiftHint", this.GetLocalizedValue("ShiftHint"))
            {
                OverrideColor = Color.Gray
            });

            MiscMethods.DrawTagTooltips(lines, extraLines, x, y);
            return true;
        }

        // 按住 Shift：显示强化进度列表
        var bossIconMap = new Dictionary<string, string>
        {
            { "史莱姆王", "[boss:7]" },
            { "克眼", "[boss:0]" },
            { "蜂后", "[boss:14]" },
            { "骷髅王", "[boss:19]" },
            { "肉山", "[boss:22]" },
            { "史莱姆皇后", "[boss:38]" },
            { "世花", "[boss:11]" },
            { "石巨人", "[boss:5]" },
            { "猪鲨", "[boss:4]" },
            { "光女", "[boss:37]" },
            { "教徒", "[boss:24]" },
            { "月总", "[boss:8]" },
        };

        var progression = new (string name, bool unlocked, string bossName)[]
        {
            ("Tier1_Block", DonQuijoteProgression.Tier1_Block, "史莱姆王"),
            ("Tier2_StabAfterDash", DonQuijoteProgression.Tier2_StabAfterDash, "克眼"),
            ("Tier3_TauntOnHit", DonQuijoteProgression.Tier3_TauntOnHit, "世界吞噬者/克脑"),
            ("Tier4_StabDRAndMove", DonQuijoteProgression.Tier4_StabDRAndMove, "蜂后"),
            ("Tier5_ComboSystem", DonQuijoteProgression.Tier5_ComboSystem, "骷髅王"),
            ("Tier6_StabReduceCooldown", DonQuijoteProgression.Tier6_StabReduceCooldown, "肉山"),
            ("Tier7_HitRestoreWing", DonQuijoteProgression.Tier7_HitRestoreWing, "史莱姆皇后"),
            ("Tier8_SpearThrow", DonQuijoteProgression.Tier8_SpearThrow, "任意机械Boss"),
            ("Tier9_ComboDecayAndCap20", DonQuijoteProgression.Tier9_ComboDecayAndCap20, "世花"),
            ("Tier10_SpearUpgrade", DonQuijoteProgression.Tier10_SpearUpgrade, "石巨人"),
            ("Tier11_WindmillErase", DonQuijoteProgression.Tier11_WindmillErase, "猪鲨"),
            ("Tier12_DashEraseHealCombo", DonQuijoteProgression.Tier12_DashEraseHealCombo, "光女"),
            ("Tier13_Revive", DonQuijoteProgression.Tier13_Revive, "教徒"),
            ("Tier14_BlockBoostWithWindmill", DonQuijoteProgression.Tier14_BlockBoostWithWindmill, "月总"),
        };

        int unlockedCount = 0;
        foreach (var item in progression)
            if (item.unlocked) unlockedCount++;

        // 标题
        extraLines.Add(new TooltipLine(Mod, "ProgressionTitle", this.GetLocalization("ProgressionTitle").Format(unlockedCount))
        {
            OverrideColor = Color.White
        });

        // 每一项
        for (int i = 0; i < progression.Length; i++)
        {
            var (nameKey, unlocked, bossName) = progression[i];
            string iconStr = "";

            if (bossName == "世界吞噬者/克脑")
            {
                iconStr = "[boss:2] [boss:23] ";
            }
            else if (bossName == "任意机械Boss")
            {
                iconStr = "[boss:25] [boss:18] [boss:16] [boss:21] ";
            }
            else if (bossIconMap.TryGetValue(bossName, out string iconTag))
            {
                iconStr = iconTag + " ";
            }

            string displayText = iconStr + this.GetLocalizedValue(nameKey);
            extraLines.Add(new TooltipLine(Mod, "Progression" + (i + 1), displayText)
            {
                OverrideColor = unlocked ? Color.Yellow : Color.Gray
            });
        }

        MiscMethods.DrawTagTooltips(lines, extraLines, x, y);
        return true;
    }
}

/// <summary>
/// 堂吉诃德「风车嘲讽」的位置欺骗：敌怪 AI 期间把目标玩家临时挪到风车中心，
/// 让敌怪对着风车打，AI 跑完立刻还原。
/// <para>
/// 还原必须满足两个前提，否则玩家会被真的传送到风车（视角、碰撞箱一起走，
/// 而且本端下一帧会把风车坐标当真实位置发给服务器）：
/// </para>
/// <list type="number">
/// <item>
/// <b>认下标，不认 npc.target</b>：还原用的玩家下标必须是 <see cref="PreAI"/> 里登记的那一个。
/// 这里的 <c>TargetClosest</c> 和原版 AI 自己都可能改写 <c>npc.target</c> ——
/// 风车通常离玩家很远，嘲弄玩家的 <c>距离 - aggro</c> 会输给旁边更近的队友，
/// 于是目标换成队友，旧写法回头读 <c>npc.target</c> 就还原了队友，
/// 被嘲讽的玩家被永久留在风车坐标上。单人有唯一玩家时不会换目标，
/// 所以这个 bug 只在多人出现。
/// </item>
/// <item>
/// <b>帧末兜底</b>：万一某只敌怪的 <see cref="PostAI"/> 没走到，
/// <see cref="DonQuijoteDecoyRestoreSystem"/> 会在本帧实体更新结束后把玩家拉回原位。
/// </item>
/// </list>
/// </summary>
public class DonQuijoteGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    /// <summary>本帧被本敌怪挪走过的玩家下标；-1 表示本帧没动过任何人。</summary>
    private int _decoyedPlayer = -1;

    public override bool PreAI(NPC npc)
    {
        // 每帧先清空：槽位复用或上一帧没走完 PostAI 时，都不该沿用旧值
        _decoyedPlayer = -1;

        int targetPlayer = npc.target;
        if (targetPlayer < 0 || targetPlayer >= Main.maxPlayers)
            return base.PreAI(npc);

        var player = Main.player[targetPlayer];
        if (player == null || !player.active || player.dead)
            return base.PreAI(npc);

        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        if (mplr.TauntTimer <= 0)
            return base.PreAI(npc);

        if (!DonQuijoteDeLaMancha.WindmillPositions.TryGetValue(targetPlayer, out Vector2 windmillPos))
            return base.PreAI(npc);

        if (DonQuijoteDecoy.Begin(targetPlayer, windmillPos))
        {
            _decoyedPlayer = targetPlayer;
            npc.TargetClosest();
        }

        return base.PreAI(npc);
    }

    public override void PostAI(NPC npc)
    {
        // 只还原本敌怪这一帧动过的那名玩家，下标在 PreAI 里就定死了
        if (_decoyedPlayer >= 0)
        {
            DonQuijoteDecoy.Restore(_decoyedPlayer);
            _decoyedPlayer = -1;
        }

        base.PostAI(npc);
    }
}

public partial class DonQuijoteDeLaManchaProj : MeleeSequenceProj
{
    public override bool LabeledAsCompleted => true;

    /// <summary>翻滚踢动作的总帧数，踢击判定弹幕 <see cref="DonQuijoteKickRoll"/> 的生命周期跟着它走。</summary>
    public const int KickDurationTicks = 22;

    public override void InitializeStandardInfo(StandardInfo standardInfo, VertexDrawStandardInfo vertexStandard)
    {
        standardInfo.itemType = ModContent.ItemType<DonQuijoteDeLaMancha>();
        vertexStandard.timeLeft = 10;
        vertexStandard.colorVec = new(0, 1, 0);
        vertexStandard.alphaFactor = 2f;

        Projectile.usesLocalNPCImmunity = true;
    }

    /// <summary>
    /// 取投掷中长枪的世界坐标，供 <see cref="DonQuijoteSpearProbe"/> 摆放判定箱；
    /// 只有处在收枪阶段时才返回 true，其余阶段判定弹幕会自己消失。
    /// </summary>
    public bool TryGetThrowingSpear(out Vector2 center)
    {
        center = default;
        if (CurrentElement is not Throwing throwing || throwing.IsCompleted || !throwing.IsReturning)
            return false;
        center = Player.Center + throwing.OffsetCenter + Player.gfxOffY * Vector2.UnitY;
        return true;
    }

    /// <summary>
    /// <see cref="DonQuijoteKickRoll"/> 撞到长枪后回调，结算交给投掷动作。
    /// </summary>
    public void TryKickSpear(Projectile roll)
    {
        if (CurrentElement is Throwing throwing)
            throwing.TryKickFromRoll(roll);
    }
    public override void UpdateStandardInfo(StandardInfo standardInfo, VertexDrawStandardInfo vertexStandard)
    {
        var mplr = Player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        int type = mplr.itemDefinition.Type;
        int timer = 60;
        if (type != 0)
        {
            var item = ContentSamples.ItemsByType[type];
            if (item.shoot != ProjectileID.None && item.noMelee && item.useTime > 0)
                timer = item.useTime;
            else if (item.useAnimation != 0)
                timer = item.useAnimation;
        }

        float attackSpeed = Player.GetAttackSpeed(DamageClass.Melee);
        int adjustedTimer = (int)Math.Round(timer / attackSpeed);
        // 命中冷却专用：standardTimer 会被投掷的 165 帧蓄力带偏，这里存一份按攻速换算的
        standardInfo.standardShotCooldown = Math.Clamp(adjustedTimer, 1, 30);

        if (Player.controlUseTile
            && SequenceModel?.CurrentElement is null or DonQuijoteDeLaManchaDash)
        {
            standardInfo.standardTimer = 10;
        }
        else if (Player.controlUp && Player.controlUseItem && SequenceModel?.CurrentElement is null or Throwing)
        {
            standardInfo.standardTimer = 165;
        }
        else
        {
            standardInfo.standardTimer = Math.Clamp(adjustedTimer, 1, 30);
        }
        standardInfo.standardColor = Color.DarkRed * (Player.GetModPlayer<DonQuijoteDeLaManchaPlayer>().StabTimeLeft > 0 ? 0.3f : 0.1f);
        standardInfo.standardOrigin = Player.GetModPlayer<DonQuijoteDeLaManchaPlayer>().StabTimeLeft > 0 ? new Vector2(.3f, .7f) : new Vector2(.1f, .9f);

        vertexStandard.scaler = 120;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        var player = Player;
        float delta = Main.rand.NextFloat(0.85f, 1.15f) * (damageDone / MathHelper.Clamp(player.GetWeaponDamage(player.HeldItem), 1, int.MaxValue));
        for (int n = 0; n < 30 * delta * (StandardInfo.dustAmount + .2f); n++)
            MiscMethods.FastDust(target.Center + Main.rand.NextVector2Unit() * Main.rand.NextFloat(0, 16f), Main.rand.NextVector2Unit() * Main.rand.NextFloat(Main.rand.NextFloat(0, 8), 16), StandardInfo.standardColor);

        base.OnHitNPC(target, hit, damageDone);
        Projectile.localNPCHitCooldown = CurrentElement switch
        {
            // 贴脸旋转：固定短间隔，枪身贴着敌人连切
            Throwing { CutActive: true } => Throwing.CutHitCooldown,
            // 投出 / 钉住 / 收枪 / 踢出：按武器攻速换算，别被 standardTimer 的 165 带成 82 帧
            Throwing => Math.Clamp(StandardInfo.standardShotCooldown / 2, 6, 40),
            _ => Math.Clamp(StandardInfo.standardTimer / 2, 1, 514),
        };

        if (CurrentElement is CustomSwooshInfo swoosh)
            swoosh.HandleHit(target, damageDone);
        else if (CurrentElement is DonQuijoteDeLaManchaDash dash)
            dash.HandleHit(target, damageDone);
    }

    private static Condition ControlUp { get; set; }
    private static Condition MouseLeft { get; set; }
    private static Condition MouseRight { get; set; }
    private static Condition StabActive { get; set; }
    private static Condition Always { get; set; }
    public override void Load()
    {
        base.Load();
        ControlUp = new("ControlUp", () => Main.LocalPlayer.controlUp);
        MouseLeft = new("MouseLeft", () => Main.LocalPlayer.controlUseItem && Main.LocalPlayer.altFunctionUse != 2);
        MouseRight = new("MouseRight", () => Main.LocalPlayer.controlUseTile || Main.LocalPlayer.altFunctionUse == 2);
        StabActive = new("StabActive", () => Main.LocalPlayer.GetModPlayer<DonQuijoteDeLaManchaPlayer>().StabTimeLeft > 0);
        Always = new("Always", () => true);
    }

    protected override void SetupSequence(Sequence sequence)
    {
        var mplr = Player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        mplr.Dashing = false;
        var outerGroup = new ConditionalMultiGroup();
        var innerGroup = new ConditionalMultiGroup();

        innerGroup.DataList.Add(new() { Wrapper = new Wrapper(new DonQuijoteDeLaManchaStab() { givenCycle = 1, rangeOffsetMin = 0, rangeOffsetMax = 1, ModifyData = new(1.00f, .5f, .5f, 1.10f, 0, 1.00f) }), Argument = new(StabActive) });

        if (DonQuijoteProgression.Tier8_SpearThrow)
            innerGroup.DataList.Add(new() { Wrapper = new Wrapper(new Throwing() { ModifyData = new(1, 1, 2, 1f, 20, 1) }), Argument = new(ControlUp) });

        innerGroup.DataList.Add(new() { Wrapper = new Wrapper(new CustomSwooshInfo()), Argument = new(Always) });
        var innerSequence = new Sequence();
        innerSequence.Groups.Add(innerGroup);

        outerGroup.DataList.Add(new() { Wrapper = new Wrapper(innerSequence), Argument = new(MouseLeft) });
        outerGroup.DataList.Add(new() { Wrapper = new Wrapper(new DonQuijoteDeLaManchaDash() { ModifyData = new(1.00f, 3.00f, 1.00f, 1.00f, 100, 10.00f) }), Argument = new(MouseRight) });
        sequence.Groups.Add(outerGroup);
    }
}

public class DonQuijoteGBItem : GlobalItem
{
    public override void Load()
    {
        On_ItemSlot.TryItemSwap += On_ItemSlot_TryItemSwap;
        MonoModHooks.Add(typeof(ItemLoader).GetMethod(nameof(ItemLoader.RightClick), BindingFlags.Static | BindingFlags.Public), DonQuijoteModifyRightClick);
        base.Load();
    }

    public static void DonQuijoteModifyRightClick(Action<Item, Player> orig, Item item, Player player)
    {
        if (!DonQuijoteDeLaMancha.Active) goto Label;
        var damageClass = item.DamageType;
        bool flag = damageClass == DamageClass.Melee || damageClass.GetEffectInheritance(DamageClass.Melee) || !damageClass.GetModifierInheritance(DamageClass.Melee).Equals(StatInheritanceData.None);
        if (item.damage <= 0 || !flag) goto Label;
        if (item.useTime == 0) goto Label;
        if (item.type == ModContent.ItemType<DonQuijoteDeLaMancha>()) goto Label;
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
        mplr.itemDefinition = new(item.type);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            mplr.SyncPlayer(-1, player.whoAmI, false);
        item.stack++;
        DonQuijoteDeLaMancha.Active = false;
    Label:
        orig.Invoke(item, player);
    }

    private void On_ItemSlot_TryItemSwap(On_ItemSlot.orig_TryItemSwap orig, Item item)
    {
        if (DonQuijoteDeLaMancha.Active) return;
        orig.Invoke(item);
    }

    public override bool CanRightClick(Item item)
    {
        if (item.type == ItemID.None) return false;
        if (!DonQuijoteDeLaMancha.Active) return false;
        var damageClass = item.DamageType;
        bool flag = damageClass == DamageClass.Melee || damageClass.GetEffectInheritance(DamageClass.Melee) || !damageClass.GetModifierInheritance(DamageClass.Melee).Equals(StatInheritanceData.None);
        if (item.damage <= 0 || !flag) return false;
        if (item.useTime == 0) return false;
        if (item.type == ModContent.ItemType<UnloadedItem>()) return false;
        if (item.type == ModContent.ItemType<DonQuijoteDeLaMancha>()) return false;
        if (DonQuijoteDeLaMancha.Active)
            return Main.mouseRightRelease = true;

        return false;
    }
}

public class WindMill : ModProjectile
{
    private static Asset<Texture2D> wheelTex;
    private bool _registered = false;

    private const int EraseCooldownTicks = 5;
    private static readonly Dictionary<int, int> _projEraseCooldown = new();

    public override void SetStaticDefaults()
    {
        wheelTex = ModContent.Request<Texture2D>("MatterRecord/Contents/DonQuijoteDeLaMancha/WindMill_Wheel");
        base.SetStaticDefaults();
    }

    public override void SetDefaults()
    {
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.friendly = true;
        Projectile.width = 106;
        Projectile.height = 136;

        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 15;

        base.SetDefaults();
    }

    public override void AI()
    {
        if (Projectile.ai[0] == 0f)
            Projectile.ai[0] = 10f;

        Projectile.ai[1] += Projectile.ai[0];

        if (Projectile.active && Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
        {
            DonQuijoteDeLaMancha.WindmillPositions[Projectile.owner] = Projectile.Center;
        }

        if (!_registered && Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
        {
            var player = Main.player[Projectile.owner];
            if (player != null)
            {
                var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                mplr.WindmillCount++;
                _registered = true;
            }
        }

        EraseEnemyProjectiles();

        base.AI();
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
        {
            var player = Main.player[Projectile.owner];
            if (player != null)
            {
                var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();
                if (mplr.WindmillCount > 0)
                    mplr.WindmillCount--;
            }
            DonQuijoteDeLaMancha.WindmillPositions.Remove(Projectile.owner);
        }
        base.OnKill(timeLeft);
    }

    public static void KillProjectile(Projectile proj)
    {
        proj.Kill();
        proj.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, proj.whoAmI);
    }

    private void EraseEnemyProjectiles()
    {
        if (!DonQuijoteProgression.Tier11_WindmillErase) return;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            // 和冲锋那边一致：hostile 才代表「会伤害玩家」。
            // 只看 friendly 会把中立/装饰弹幕一起删掉。
            if (!p.active || p.friendly || !p.hostile)
                continue;
            if (!p.Hitbox.Intersects(Projectile.Hitbox))
                continue;

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                if (CanSendErase(i))
                    WindMillEraseSync.Get(i).Send();
                p.Kill();
            }
            else
            {
                KillProjectile(p);
            }
        }
    }

    private bool CanSendErase(int index)
    {
        int now = (int)Main.GameUpdateCount;
        if (_projEraseCooldown.TryGetValue(index, out int last) && now - last < EraseCooldownTicks)
            return false;
        _projEraseCooldown[index] = now;
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float progress = 1f - Projectile.timeLeft / 600f;
        float alpha = 1f;
        if (progress < 0.1f)
            alpha = progress / 0.1f;
        else if (progress > 0.9f)
            alpha = (1f - progress) / 0.1f;
        lightColor *= alpha;
        return true;
    }

    public override void PostDraw(Color lightColor)
    {
        Main.spriteBatch.Draw(wheelTex.Value, Projectile.Center + new Vector2(0, -12) - Main.screenPosition, null, lightColor, Projectile.ai[1], new Vector2(53, 55), 1f, 0, 0);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player player = Main.player[Projectile.owner];
        if (player == null) return;
        var mplr = player.GetModPlayer<DonQuijoteDeLaManchaPlayer>();

        mplr.TryAddCombo();

        for (int i = 0; i < 5; i++)
        {
            Dust.NewDust(target.Center, 10, 10, DustID.Firework_Red, Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-3f, 3f));
        }

        base.OnHitNPC(target, hit, damageDone);
    }
}
