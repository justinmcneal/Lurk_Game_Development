using System;
using UnityEngine.SceneManagement;

[Flags]
public enum TutorialActionFlags
{
    None = 0,
    Move = 1 << 0,
    Look = 1 << 1,
    Jump = 1 << 2,
    Sprint = 1 << 3,
    Crouch = 1 << 4,
    Attack = 1 << 5,
    Pickup = 1 << 6,
    Throw = 1 << 7,
    Backpack = 1 << 8,
    Interact = 1 << 9,
    StoreToBackpack = 1 << 10,
    All = ~0
}

public static class TutorialRuntimeGate
{
    private const string TutorialSceneName = "TutorialScene";
    public static bool IsEnabled { get; private set; }
    public static TutorialActionFlags AllowedActions { get; private set; } = TutorialActionFlags.All;

    public static bool IsAllowed(TutorialActionFlags action)
    {
        // Recover safely if the gate stayed enabled outside tutorial flow.
        if (IsEnabled && !IsTutorialSceneActive())
            Disable();

        if (!IsEnabled)
            return true;

        return (AllowedActions & action) == action;
    }

    public static void Enable(TutorialActionFlags allowed)
    {
        IsEnabled = true;
        AllowedActions = allowed;
    }

    public static void Disable()
    {
        IsEnabled = false;
        AllowedActions = TutorialActionFlags.All;
    }

    private static bool IsTutorialSceneActive()
    {
        string active = SceneManager.GetActiveScene().name;
        return string.Equals(active, TutorialSceneName, StringComparison.OrdinalIgnoreCase);
    }
}
