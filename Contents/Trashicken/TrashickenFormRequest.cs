using System;
using NetSimplified;
using NetSimplified.Syncing;

namespace MatterRecord.Contents.Trashicken;

/// <summary>
/// 客户端请求切换全局形态（客户端 → 服务器）。服务器写入 <see cref="TrashickenWorld"/> 后广播给所有客户端。
/// </summary>
[AutoSync]
internal class TrashickenFormRequest : NetModule
{
    private byte _form;

    public static TrashickenFormRequest Get(TrashickenForm form)
    {
        var packet = NetModuleLoader.Get<TrashickenFormRequest>();
        packet._form = (byte)form;
        return packet;
    }

    public override void Receive()
    {
        if (Main.netMode != NetmodeID.Server || !Enum.IsDefined(typeof(TrashickenForm), _form))
            return;

        TrashickenWorld.SetForm((TrashickenForm)_form);
    }
}
