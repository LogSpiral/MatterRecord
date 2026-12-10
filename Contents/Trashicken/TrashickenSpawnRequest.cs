using Microsoft.Xna.Framework;
using NetSimplified;
using NetSimplified.Syncing;
using Terraria.DataStructures;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 在某处生成一只垃鸡。参照 DragonLens 的 NPCSpawner 做法：所有端本地 <see cref="NPC.NewNPC"/>，
/// 不依赖原版 SyncNPC 同步。
/// <para>客户端调 <see cref="Spawn"/>：本地生成 + 发包给服务器（runLocally 保证本地也执行 Receive）。</para>
/// <para>服务器 <see cref="Receive"/>：本地生成 + 转发给除发送者外的所有客户端。</para>
/// <para>其他客户端 <see cref="Receive"/>：本地生成，不再转发。</para>
/// </summary>
[AutoSync]
internal class TrashickenSpawnRequest : NetModule
{
    private Vector2 _position;

    /// <summary>客户端调用：本地生成 + 发包同步。单人模式下只本地生成。</summary>
    public static void Spawn(Vector2 position)
    {
        var packet = NetModuleLoader.Get<TrashickenSpawnRequest>();
        packet._position = position;
        packet.Send(runLocally: true);
    }

    public override void Receive()
    {
        // 所有端本地直接生成（DragonLens 做法，不走 SyncNPC）
        NPC.NewNPC(new EntitySource_Misc("TrashickenWand"), (int)_position.X, (int)_position.Y, ModContent.NPCType<Trashicken>());

        // 服务器转发给除发送者外的所有客户端，避免发送者重复生成
        if (Main.netMode is NetmodeID.Server)
            Send(-1, Sender);
    }
}
