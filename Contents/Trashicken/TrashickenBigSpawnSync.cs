using NetSimplified;
using NetSimplified.Syncing;

namespace MatterRecord.Contents.Trashicken;

/// <summary>服务器 → 客户端：大垃鸡生成开关变了。</summary>
[AutoSync]
internal class TrashickenBigSpawnSync : NetModule
{
    private byte _disabled;

    public static TrashickenBigSpawnSync Get(bool disabled)
    {
        var packet = NetModuleLoader.Get<TrashickenBigSpawnSync>();
        packet._disabled = (byte)(disabled ? 1 : 0);
        return packet;
    }

    public override void Receive()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        TrashickenWorld.ApplyBigSpawnFromNetwork(_disabled == 1);
    }
}

/// <summary>客户端 → 服务器：请求切换大垃鸡生成开关。</summary>
[AutoSync]
internal class TrashickenBigSpawnRequest : NetModule
{
    private byte _disabled;

    public static TrashickenBigSpawnRequest Get(bool disabled)
    {
        var packet = NetModuleLoader.Get<TrashickenBigSpawnRequest>();
        packet._disabled = (byte)(disabled ? 1 : 0);
        return packet;
    }

    public override void Receive()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        TrashickenWorld.SetBigSpawnDisabled(_disabled == 1);
    }
}

/// <summary>服务器 → 客户端：大垃鸡被击败了（Boss Checklist 进度）。</summary>
[AutoSync]
internal class TrashickenDownedSync : NetModule
{
    public static TrashickenDownedSync Get() => NetModuleLoader.Get<TrashickenDownedSync>();

    public override void Receive()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        TrashickenWorld.ApplyDefeatedFromNetwork();
    }
}
