namespace MatterRecord.Contents.Trashicken;

/// <summary>Trashicken 的行为形态，由服务器写入并同步。</summary>
public enum TrashickenForm : byte
{
    /// <summary>和平：只找垃圾吃，友善。</summary>
    Peaceful = 0,

    /// <summary>进攻：没有垃圾可吃时，追击受伤的敌怪，仍然友善。</summary>
    Hunter = 1,

    /// <summary>自爆：变为敌对，飞向最近的玩家并爆炸。</summary>
    Kamikaze = 2,
}
