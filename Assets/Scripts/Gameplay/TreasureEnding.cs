/// <summary>
/// 两条寻宝路线对应的结局。
/// Auto 表示由宝箱根据所在路线自动判断，仅用于场景里尚未手动指定的宝箱。
/// </summary>
public enum TreasureEnding
{
    Auto,
    Valley,
    Forest
}

/// <summary>
/// 结局名称与称号文案。主菜单介绍、通关界面共用同一份文字，避免两处不一致。
/// </summary>
public static class TreasureEndingInfo
{
    public const string ValleyTreasureName = "危险山谷宝藏";
    public const string ValleyExplorerTitle = "山谷探险者";
    public const string ForestTreasureName = "神秘森林宝藏";
    public const string ForestExplorerTitle = "森林探索者";

    public static TreasureEnding Resolve(TreasureEnding ending)
    {
        return ending == TreasureEnding.Forest ? TreasureEnding.Forest : TreasureEnding.Valley;
    }

    public static string GetTreasureName(TreasureEnding ending)
    {
        return ending == TreasureEnding.Forest ? ForestTreasureName : ValleyTreasureName;
    }

    public static string GetExplorerTitle(TreasureEnding ending)
    {
        return ending == TreasureEnding.Forest ? ForestExplorerTitle : ValleyExplorerTitle;
    }
}
