using System;

public enum LoreStage
{
    Level1 = 1,
    Level2 = 2,
    Level3 = 3
}

public enum LorePlacementBand
{
    CriticalPath = 0,
    SideRoute = 1,
    HighRisk = 2
}

[Flags]
public enum MonsterContext
{
    None = 0,
    MonsterA = 1 << 0,
    MonsterB = 1 << 1,
    Both = MonsterA | MonsterB
}
