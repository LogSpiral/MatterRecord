using Microsoft.Xna.Framework;
using System;
using System.IO;
using NetSimplified;
using NetSimplified.Syncing;
using Terraria.ModLoader.IO;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// Trashicken 的全局形态（世界状态）：控制器切换后对世界里所有垃鸡生效，随世界存档，进服时随世界数据同步。
/// <para>控制器只能设 Peaceful / Hunter；Kamikaze 只在大垃鸡存在时生效（见 <see cref="EffectiveForm"/>），大垃鸡消失后自动恢复。</para>
/// <para>只有服务器/单人端能改；联机客户端发 <see cref="TrashickenFormRequest"/>，由服务器写入后经 <see cref="TrashickenFormSync"/> 广播。</para>
/// </summary>
public class TrashickenWorld : ModSystem
{
    /// <summary>控制器设定的形态，只会是 Peaceful 或 Hunter。</summary>
    public static TrashickenForm Form { get; private set; } = TrashickenForm.Peaceful;

    /// <summary>
    /// 世界里是否存在大垃鸡。按帧惰性缓存，同一帧内任意时刻读到的值一致。
    /// <para>必须支持“同帧立刻生效”：大垃鸡在某个垃鸡的 AI 里生成后，同一帧里排在后面的垃鸡
    /// 要马上翻成敌对，否则它们仍算友好，会被大垃鸡的接触伤害直接打死。
    /// 所以生成/死亡时要调 <see cref="InvalidateBigActive"/> 作废缓存。</para>
    /// </summary>
    public static bool BigActive
    {
        get
        {
            long stamp = Main.GameUpdateCount;
            if (_bigActiveStamp != stamp)
            {
                _bigActiveStamp = stamp;
                _bigActiveCached = NPC.AnyNPCs(ModContent.NPCType<BigTrashicken>());
            }
            return _bigActiveCached;
        }
    }

    private static long _bigActiveStamp = long.MinValue;
    private static bool _bigActiveCached;

    /// <summary>大垃鸡生成或死亡时调用，让同一帧内后续读取立刻看到新状态。</summary>
    public static void InvalidateBigActive() => _bigActiveStamp = long.MinValue;

    /// <summary>垃鸡实际使用的形态：大垃鸡存在时强制自爆。</summary>
    public static TrashickenForm EffectiveForm => BigActive ? TrashickenForm.Kamikaze : Form;

    /// <summary>
    /// 玩家用遥控器在背包里关掉「大垃鸡生成」后为 true，随世界存档。
    /// <para>关掉时垃鸡吃垃圾只会正常成长，不会转化成大垃鸡；开启后恢复。</para>
    /// </summary>
    public static bool BigSpawnDisabled { get; private set; }

    public static void SetBigSpawnDisabled(bool disabled)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || disabled == BigSpawnDisabled)
            return;

        BigSpawnDisabled = disabled;
        if (Main.netMode == NetmodeID.Server)
            TrashickenBigSpawnSync.Get(disabled).Send();
    }

    internal static void ApplyBigSpawnFromNetwork(bool disabled) => BigSpawnDisabled = disabled;

    /// <summary>大垃鸡是否已经被击败过（Boss Checklist 用），随世界存档。</summary>
    public static bool BigTrashickenDefeated { get; private set; }

    internal static void MarkBigTrashickenDefeated()
    {
        if (BigTrashickenDefeated)
            return;

        BigTrashickenDefeated = true;
        if (Main.netMode == NetmodeID.Server)
            TrashickenDownedSync.Get().Send();
    }

    internal static void ApplyDefeatedFromNetwork() => BigTrashickenDefeated = true;

    /// <summary>有垃鸡正在播进化动画（相机拉视角用，纯本地视觉状态，不同步）。</summary>
    public static bool EvolveActive { get; internal set; }

    /// <summary>进化动画的中心位置。</summary>
    public static Vector2 EvolveCenter { get; internal set; }

    public static void SetForm(TrashickenForm form)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || form == Form || form == TrashickenForm.Kamikaze)
            return;

        Form = form;
        if (Main.netMode == NetmodeID.Server)
            TrashickenFormSync.Get(form).Send();
    }

    internal static void ApplyFromNetwork(TrashickenForm form) => Form = Sanitize(form);

    private static TrashickenForm Sanitize(TrashickenForm form)
        => form == TrashickenForm.Hunter ? TrashickenForm.Hunter : TrashickenForm.Peaceful;

    private static TrashickenForm Parse(byte value)
        => Sanitize(Enum.IsDefined(typeof(TrashickenForm), value) ? (TrashickenForm)value : TrashickenForm.Peaceful);

    public override void ClearWorld()
    {
        Form = TrashickenForm.Peaceful;
        BigSpawnDisabled = false;
        BigTrashickenDefeated = false;
        InvalidateBigActive();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag["form"] = (byte)Form;
        tag["bigSpawnDisabled"] = BigSpawnDisabled;
        tag["bigDefeated"] = BigTrashickenDefeated;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Form = tag.TryGet("form", out byte value) ? Parse(value) : TrashickenForm.Peaceful;
        BigSpawnDisabled = tag.TryGet("bigSpawnDisabled", out bool disabled) && disabled;
        BigTrashickenDefeated = tag.TryGet("bigDefeated", out bool defeated) && defeated;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((byte)Form);
        writer.Write(BigSpawnDisabled);
        writer.Write(BigTrashickenDefeated);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Form = Parse(reader.ReadByte());
        BigSpawnDisabled = reader.ReadBoolean();
        BigTrashickenDefeated = reader.ReadBoolean();
    }
}

/// <summary>服务器 → 客户端：控制器设定的形态变了。</summary>
[AutoSync]
internal class TrashickenFormSync : NetModule
{
    private byte _form;

    public static TrashickenFormSync Get(TrashickenForm form)
    {
        var packet = NetModuleLoader.Get<TrashickenFormSync>();
        packet._form = (byte)form;
        return packet;
    }

    public override void Receive()
    {
        if (Main.netMode == NetmodeID.Server || !Enum.IsDefined(typeof(TrashickenForm), _form))
            return;

        TrashickenWorld.ApplyFromNetwork((TrashickenForm)_form);
    }
}
