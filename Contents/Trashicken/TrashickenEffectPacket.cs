using Microsoft.Xna.Framework;
using NetSimplified;
using NetSimplified.Syncing;
using Terraria.Audio;

namespace MatterRecord.Contents.Trashicken;

internal enum TrashickenEffectKind : byte
{
    Eat,
    Split,
    Explosion,
}

/// <summary>
/// 服务器 → 客户端：Trashicken 的粒子和音效。
/// <para>AI 在服务器结算，客户端看不到服务器上生成的粒子，所以统一走这个包。单人模式不发包，直接本地播放。</para>
/// </summary>
[AutoSync]
internal class TrashickenEffectPacket : NetModule
{
    private byte _kind;
    private Vector2 _position;

    public static void Play(TrashickenEffectKind kind, Vector2 position)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            Spawn(kind, position);
            return;
        }

        var packet = NetModuleLoader.Get<TrashickenEffectPacket>();
        packet._kind = (byte)kind;
        packet._position = position;
        packet.Send();
    }

    public override void Receive()
    {
        if (Main.netMode == NetmodeID.Server) return;

        Spawn((TrashickenEffectKind)_kind, _position);
    }

    private static void Spawn(TrashickenEffectKind kind, Vector2 position)
    {
        switch (kind)
        {
            case TrashickenEffectKind.Eat:
                Burst(position, DustID.GreenTorch, 10, 3f, 2f);
                break;

            case TrashickenEffectKind.Split:
                Burst(position, DustID.Cloud, 15, 3f, 2f);
                SoundEngine.PlaySound(SoundID.NPCHit1, position);
                break;

            case TrashickenEffectKind.Explosion:
                Burst(position, DustID.Smoke, 30, 10f, 2f);
                Burst(position, DustID.Torch, 20, 15f, 3f);
                SoundEngine.PlaySound(SoundID.Item14, position);
                break;
        }
    }

    private static void Burst(Vector2 position, int dustType, int count, float speed, float scale)
    {
        for (int i = 0; i < count; i++)
        {
            Dust dust = Dust.NewDustPerfect(position, dustType, Main.rand.NextVector2Circular(speed, speed), 100, default, scale);
            dust.noGravity = true;
        }
    }
}
