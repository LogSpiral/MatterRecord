using MatterRecord.Contents.Recorder.Dialogue;
using MatterRecord.Contents.TheInterpretationOfDreams;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader.IO;
using Terraria.UI.Chat;
using Terraria.Utilities;

namespace MatterRecord.Contents.Recorder;

public partial class Recorder
{
    private static string UnlockRecord(int type, IRecordBookItem recordBook, bool fromReward = false)
    {
        static string Dialogue(string key) => Language.GetTextValue($"Mods.MatterRecord.Dialogue.Recorder.{key}");
        RecorderSystem.SetUnlock(recordBook);
        string chatResult;
        if (fromReward && recordBook.RecordType == ItemRecords.LordOfTheFlies)
            chatResult = Dialogue("PetFoundDialogue");
        else
            chatResult = Dialogue(recordBook.RecordType.ToString() + "Unlocking");
        currentChat = "...";
        currentChatIcon = -1;
        chatTimer = 0;
        Main.npcChatText = "...";
        RecorderSystem.StartUnlockAnimation(type);
        RecorderSystem.OnEndAnimation = delegate
        {
            currentChat = chatResult;
            currentChatIcon = -1;
            chatTimer = 0;
        };
        return chatResult;
    }

    private static string currentChat;
    /// <summary>当前闲聊对应的记录物品类型，-1 表示没有；句尾图标的 [i:] 标签由它生成。</summary>
    private static int currentChatIcon = -1;
    private static int chatTimer;

    private static bool askForSlimeThisTime;
    private static bool askForSlimeTriggered;
    private static string cachedItemName;
    private bool _lifeCrystalOptionActive;

    public override string GetChat()
    {
        chatTimer = 0;
        string chatResult;
        static string Dialogue(string key) => Language.GetTextValue($"Mods.MatterRecord.Dialogue.Recorder.{key}");
        static string DialogueWithArgs(string key, params object[] args) => Language.GetTextValue($"Mods.MatterRecord.Dialogue.Recorder.{key}", args);
        var recordPlayer = Main.LocalPlayer.GetModPlayer<RecorderPlayer>();
        if (!recordPlayer.MetWithRecorder)
        {
            chatResult = DialogueWithArgs("FirstMeet.1", NPC.GivenName);
            currentChat = chatResult;
            currentChatIcon = -1;
            return " ";
        }
        askForSlimeThisTime = !DreamWorld.UsedZoologistDream && !NPC.AnyNPCs(ModContent.NPCType<DreamSlime>()) && Main.rand.NextBool(10);

        #region 闲聊
        WeightedRandom<(string text, int icon)> chat = new();
        chat.Add((DialogueWithArgs("StandardDialogue1", Main.LocalPlayer.name), -1));
        chat.Add((Dialogue("StandardDialogue2"), -1));
        chat.Add((Dialogue("StandardDialogue3"), -1));
        chat.Add((Dialogue("StandardDialogue4"), -1));
        #endregion

        #region 特殊物品闲聊
        // 主背包和装备栏都查：穿在身上的饰品也算“带着”这本记录
        HashSet<ItemRecords> seenRecords = [];
        Item[][] containers = [Main.LocalPlayer.inventory, Main.LocalPlayer.armor];
        foreach (var container in containers)
        {
            foreach (var item in container)
            {
                if (item.ModItem is not IRecordBookItem { RecordType: not ItemRecords.Faust } recordBook
                    || !recordBook.IsRecordUnlocked
                    || !seenRecords.Add(recordBook.RecordType))
                    continue;

                string text = recordBook.RecordType is ItemRecords.CompendiumOfMateriaMedica
                    ? DialogueWithArgs(recordBook.RecordType.ToString() + "Unlocked", Main.LocalPlayer.name)
                    : Dialogue(recordBook.RecordType.ToString() + "Unlocked");
                chat.Add((text, item.type));
            }
        }
        #endregion

        #region NPC相关闲聊
        int guideIndex = NPC.FindFirstNPC(NPCID.Guide);
        if (guideIndex != -1)
            chat.Add((DialogueWithArgs("GuideDialogue", Main.npc[guideIndex].GivenName), -1));

        int anglerIndex = NPC.FindFirstNPC(NPCID.Angler);
        if (anglerIndex != -1)
            chat.Add((DialogueWithArgs("AnglerDialogue", Main.npc[anglerIndex].GivenName), -1));

        int pirateIndex = NPC.FindFirstNPC(NPCID.Pirate);
        if (pirateIndex != -1 && anglerIndex != -1)
            chat.Add((DialogueWithArgs("PirateDialogue", Main.npc[pirateIndex].GivenName, Main.npc[anglerIndex].GivenName), -1));

        int princessIndex = NPC.FindFirstNPC(NPCID.Princess);
        if (princessIndex != -1)
            chat.Add((DialogueWithArgs("PrincessDialogue", Main.npc[princessIndex].GivenName), -1));
        #endregion

        (chatResult, currentChatIcon) = chat.Get();
        currentChat = chatResult;
        return " ";
    }

    private static Dictionary<int, ItemRecords> RewardDictionary => RecorderSystem.RewardDictionary;

    private string GetSecondaryButtonText()
    {
        #region 首次见面
        var recordPlayer = Main.LocalPlayer.GetModPlayer<RecorderPlayer>();
        if (!recordPlayer.MetWithRecorder)
        {
            var text = Language.GetTextValue($"Mods.MatterRecord.Dialogue.Recorder.FirstMeet.2");
            int length = currentChat.Length;
            int timer = chatTimer - length - 15;
            timer /= 2;
            if (timer <= 0) return string.Empty;
            if (timer >= text.Length) return text;
            return text[..timer];
        }
        #endregion

        #region 生命水晶选项
        var localPlayer = Main.LocalPlayer.GetModPlayer<RecorderLocalPlayer>();
        bool hasLifeCrystal = Main.LocalPlayer.HasItem(ItemID.LifeCrystal);
        if (localPlayer.LocalData.LifeCrystalCounter == 2 && hasLifeCrystal)
        {
            _lifeCrystalOptionActive = true;
            return this.GetLocalizedValue("GiveLifeCrystal");
        }
        #endregion

        #region 请求寻找宠物史莱姆
        if (askForSlimeThisTime)
        {
            _lifeCrystalOptionActive = false;
            return this.GetLocalizedValue("FindSlime");
        }
        #endregion

        #region 找到史莱姆奖励
        bool findSlime = !RecorderSystem.CheckUnlock(ItemRecords.LordOfTheFlies) && NPC.AnyNPCs(ModContent.NPCType<DreamSlime>());
        if (findSlime)
        {
            _lifeCrystalOptionActive = false;
            return $"{this.GetLocalizedValue("Reward")} ({Language.GetTextValue($"Mods.MatterRecord.Items.LordOfTheFlies.DisplayName")})";
        }
        #endregion

        #region 收集道具奖励
        int count = RecorderSystem.GetUnlockCountWithoutRewards();
        if (RewardDictionary.TryGetValue(count, out var reward))
        {
            if (!RecorderSystem.CheckUnlock(reward))
            {
                _lifeCrystalOptionActive = false;
                return $"{this.GetLocalizedValue("Reward")} ({Language.GetTextValue($"Mods.MatterRecord.Items.{reward}.DisplayName")})";
            }
        }
        #endregion

        #region 解锁道具
        if (string.IsNullOrEmpty(cachedItemName) || (int)(Main.GlobalTimeWrappedHourly * 60) % 10 == 0)
        {
            foreach (var item in Main.LocalPlayer.inventory)
            {
                if (item.ModItem is not IRecordBookItem recordBook || recordBook.IsRecordUnlocked) continue;
                cachedItemName = item.Name;
                break;
            }
        }
        if (cachedItemName != null)
        {
            _lifeCrystalOptionActive = false;
            return $"{this.GetLocalizedValue("Collect")} ({cachedItemName})";
        }
        #endregion

        #region 收集进度文本
        _lifeCrystalOptionActive = false;
        return this.GetLocalization("Progress").Format($"({RecorderSystem.GetUnlockCount()}/{(int)ItemRecords.Count})");
        #endregion
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        if (chatTimer == 0)
            cachedItemName = null;
        if (chatTimer == 0 || (int)(Main.GlobalTimeWrappedHourly * 60) % 2 == 0)
            chatTimer++;
        if (currentChat != null)
        {
            int length = currentChat.Length;
            if (chatTimer <= length)
            {
                string shown = currentChat[..chatTimer];
                // 打字完成后才把记录图标补到句尾。
                // 先按对话框宽度把文本排成行，再把最后一行压到放得下图标，
                // 避免 WordwrapStringSmart 把 [i:] 标签从行尾切开、画成两个图标。
                if (chatTimer >= length && currentChatIcon >= 0)
                    shown = AppendIconToLastLine(shown, currentChatIcon);
                Main.npcChatText = shown;
            }
        }
        if (RecorderSystem.GetUnlockCount() > 0)
            button = this.GetLocalizedValue("Copy");
        button2 = GetSecondaryButtonText();
    }

    /// <summary>
    /// 把记录图标的 [i:] 标签推到文本最后一行的最右侧。
    /// <para>不改动原文：只测量最后一行的宽度，在末尾补空格把图标顶到右边，
    /// 避免之前拼接 WordwrapStringSmart 分行结果导致的漏字。</para>
    /// <para>如果最后一行连图标都放不下，就让图标另起一行并靠右。</para>
    /// </summary>
    private static string AppendIconToLastLine(string text, int iconType)
    {
        const int MaxWidth = 460;              // Main.PrepareCache 使用的对话宽度
        const float IconWidth = 32f * 0.65f;   // ItemSnippet.GetStringLength
        var font = FontAssets.MouseText.Value;
        float spaceWidth = font.MeasureString(" ").X;

        if (spaceWidth <= 0f)
            return text + $" [i:{iconType}]";

        var lines = Utils.WordwrapStringSmart(text, Color.White, font, MaxWidth, 20);
        if (lines.Count == 0)
            return text + $" [i:{iconType}]";

        float lastWidth = ChatManager.GetStringSize(font, lines[^1].ToArray(), Vector2.One).X;
        float available = MaxWidth - lastWidth - IconWidth;

        // 同一行放不下图标：另起一行，靠右
        if (available < spaceWidth)
        {
            int fill = (int)((MaxWidth - IconWidth) / spaceWidth);
            return text + "\n" + new string(' ', Math.Max(0, fill)) + $"[i:{iconType}]";
        }

        int spaces = (int)(available / spaceWidth);
        return text + new string(' ', spaces) + $"[i:{iconType}]";
    }

    private void OnSecondaryButtonClicked()
    {
        // 优先处理生命水晶
        if (_lifeCrystalOptionActive)
        {
            var localPlayer = Main.LocalPlayer.GetModPlayer<RecorderLocalPlayer>();
            bool hasLifeCrystal = Main.LocalPlayer.HasItem(ItemID.LifeCrystal);
            if (localPlayer.LocalData.LifeCrystalCounter == 2 && hasLifeCrystal)
            {
                int itemIndex = Main.LocalPlayer.FindItem(ItemID.LifeCrystal);
                if (itemIndex != -1)
                {
                    // 消耗一个生命水晶
                    Main.LocalPlayer.inventory[itemIndex].stack--;
                    if (Main.LocalPlayer.inventory[itemIndex].stack <= 0)
                        Main.LocalPlayer.inventory[itemIndex].TurnToAir();

                    // 增加本地额外生命
                    localPlayer.LocalData.ExtraLife += 20;
                    localPlayer.SaveData();
                    ExtraLifeWorldDataIncreaseSync.Get().Send(runLocally: true);
                    SetChatText(this.GetLocalizedValue("LifeCrystalHealed"));
                }
            }
            _lifeCrystalOptionActive = false;
            return;
        }

        // 原有的其他逻辑
        var type = ModContent.ItemType<TheAdventureofSherlockHolmes.TheAdventureofSherlockHolmes>();
        var typ2 = ModContent.ItemType<TheoryOfFreedom.TheoryOfFreedom>();

        #region 辅助函数
        static void SpawnItemAndUnlock(NPC npc, int itemType)
        {
            var index = Item.NewItem(new EntitySource_Gift(npc), Main.LocalPlayer.Hitbox, itemType);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncItem, -1, -1, null, index, 1f);
            if (Main.item[index].ModItem is IRecordBookItem recordBook)
                UnlockRecord(Main.item[index].type, recordBook, true);
        }
        #endregion

        #region 首次见面
        var recordPlayer = Main.LocalPlayer.GetModPlayer<RecorderPlayer>();
        if (!recordPlayer.MetWithRecorder)
        {
            recordPlayer.MetWithRecorder = true;
            var index = Item.NewItem(new EntitySource_Gift(NPC), Main.LocalPlayer.Hitbox, ModContent.ItemType<Faust.Faust>());
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncItem, -1, -1, null, index, 1f);
            index = Item.NewItem(new EntitySource_Gift(NPC), Main.LocalPlayer.Hitbox, ModContent.ItemType<ImperfectPage.ImperfectPage>());
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncItem, -1, -1, null, index, 1f);
            RecorderSystem.SetUnlock(ItemRecords.Faust);
            SetChatText(Language.GetTextValue("Mods.MatterRecord.Dialogue.Recorder.FirstMeet.3"));
            return;
        }
        #endregion

        #region 请求寻找宠物史莱姆
        if (askForSlimeThisTime)
        {
            SetChatText(this.GetLocalizedValue("FindSlimeDialogue"));
            askForSlimeThisTime = false;
            askForSlimeTriggered = true;
            return;
        }
        #endregion

        #region 找到史莱姆奖励
        if (!RecorderSystem.CheckUnlock(ItemRecords.LordOfTheFlies) && NPC.AnyNPCs(ModContent.NPCType<DreamSlime>()))
        {
            SpawnItemAndUnlock(NPC, ModContent.ItemType<LordOfTheFlies.LordOfTheFlies>());
            return;
        }
        #endregion

        #region 收集道具奖励
        var count = RecorderSystem.GetUnlockCountWithoutRewards();
        if (RewardDictionary.TryGetValue(count, out var reward) && !RecorderSystem.CheckUnlock(reward) && RecorderSystem.Instance.RecordToItemType.TryGetValue(reward, out var id))
        {
            SpawnItemAndUnlock(NPC, id);
            return;
        }
        #endregion

        #region 解锁道具
        foreach (var item in Main.LocalPlayer.inventory)
        {
            if (item.ModItem is not IRecordBookItem recordBook
                || recordBook.IsRecordUnlocked) continue;
            UnlockRecord(item.type, recordBook);
            return;
        }
        #endregion

        #region 收集进度文本
        KeyValuePair<int, ItemRecords>? target = null;
        foreach (var pair in RewardDictionary)
            if (pair.Key > count && (target == null || target.Value.Key > pair.Key))
                target = pair;

        if (target != null)
        {
            var content = this.GetLocalization("HowManyRequiredForReward").Format(target.Value.Key - count);
            SetChatText(content);
        }
        else
        {
            var totalCount = RecorderSystem.GetUnlockCount();
            if (totalCount == (int)ItemRecords.Count)
            {
                SetChatText(this.GetLocalizedValue("AllRecordUnlocked"));
            }
            else
            {
                var content = this.GetLocalization("HowManyRequiredToFullClear").Format((int)ItemRecords.Count - totalCount);
                SetChatText(content);
            }
        }
        #endregion
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
            shopName = SHOPNAME;
        else
            OnSecondaryButtonClicked();
    }

    private void SetChatText(string content)
    {
        currentChat = content;
        currentChatIcon = -1;
        chatTimer = 0;
        Main.npcChatText = " ";
    }

    public override void SaveData(TagCompound tag)
    {
        tag["s"] = askForSlimeTriggered;
    }

    public override void LoadData(TagCompound tag)
    {
        if (tag.TryGet<bool>("s", out var flag))
            askForSlimeTriggered = flag;
        else
            askForSlimeTriggered = false;
    }
}