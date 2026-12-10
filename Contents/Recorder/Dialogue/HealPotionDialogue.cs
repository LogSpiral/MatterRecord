using Terraria.Localization;

namespace MatterRecord.Contents.Recorder.Dialogue
{
    /// <summary>
    /// 「忘带药水」电台事件：按住快速治疗键、但背包里没有任何治疗药水时触发。
    /// <para>一共两次。第一次说「看起来有人忘带药水了？」，第二次说「你的药水哪去了？真是……」，
    /// 说第一句的同时往背包里塞 5 瓶弱效治疗药水。两次用完不再触发。</para>
    /// </summary>
    public class HealPotionDialogue : DialogueModule
    {
        /// <summary>最多触发几次。</summary>
        private const int MaxTriggers = 2;

        /// <summary>两句台词之间的间隔（帧）。</summary>
        private const int LineInterval = 120;

        private readonly RecorderLocalPlayer _player;
        private int _stage;
        private int _timer;
        private int _targetDelay;
        private bool _prevQuickHeal;

        public override bool IsActive => _stage != 0;

        public HealPotionDialogue(RecorderLocalPlayer player)
        {
            _player = player;
        }

        public override void OnEnterWorld(Player player, LocalTriggerData data)
        {
            _prevQuickHeal = false;
        }

        public override void PostUpdate(Player player, LocalTriggerData data)
        {
            bool pressed = player.controlQuickHeal && !_prevQuickHeal;
            _prevQuickHeal = player.controlQuickHeal;

            // 电台要先调频完成、记录者在场，且两次没用完；同一时间只跑一段对话
            if (_stage == 0 && pressed
                && data.TuningCounter == 2
                && _player.GetFirstRecorder() != null
                && data.HealPotionCounter < MaxTriggers
                && !_player.AnyModuleActive
                && !HasHealingPotion(player))
            {
                data.HealPotionCounter++;
                _player.SaveData();

                _stage = 1;
                _timer = 0;
                _targetDelay = 0;
            }

            if (_stage == 0)
                return;

            _timer++;
            if (_timer < _targetDelay)
                return;

            switch (_stage)
            {
                case 1:
                    // 按需求：说这句话的时候就把药水塞进背包
                    GivePotions(player);
                    _player.SendMessageWithBubble(NinaBubble, Line(data.HealPotionCounter, 1));
                    _stage = 2;
                    _timer = 0;
                    _targetDelay = LineInterval;
                    break;

                case 2:
                    _player.SendMessageWithBubble(NinaBubble, Line(data.HealPotionCounter, 2));
                    _stage = 0;
                    break;
            }
        }

        public override void OnHurt(Player player, LocalTriggerData data, Player.HurtInfo info) { }

        private static string NinaBubble => Language.GetTextValue("Mods.MatterRecord.Dialogue.Recorder.NinaBubble");

        /// <summary>第 count 次触发的第 line 句。</summary>
        private static string Line(int count, int line)
            => Language.GetTextValue($"Mods.MatterRecord.Dialogue.Recorder.HealPotion{(count - 1) * 2 + line}");

        /// <summary>背包里有没有能回血的药水。</summary>
        private static bool HasHealingPotion(Player player)
        {
            foreach (Item item in player.inventory)
            {
                if (!item.IsAir && item.potion && item.healLife > 0)
                    return true;
            }

            return false;
        }

        /// <summary>往背包空位塞 5 瓶弱效治疗药水；没位置就掉在脚下。</summary>
        private static void GivePotions(Player player)
        {
            Item potions = new(ItemID.LesserHealingPotion) { stack = 5 };

            for (int i = 0; i < player.inventory.Length; i++)
            {
                if (player.inventory[i].IsAir)
                {
                    player.inventory[i] = potions;
                    return;
                }
            }

            player.QuickSpawnItem(player.GetSource_Misc("RecorderRadio"), potions);
        }
    }
}
