using UnityEngine;

[CreateAssetMenu(fileName = "OxygenConfig", menuName = "ScriptableObjects/OxygenConfig")]
public class OxygenConfig : ScriptableObject
{
    [Header("Start / Limits")]
    public float startOxygenSeconds = 300f;   // 5 minutes
    public float maxOxygenSeconds = 600f;     // 10 minutes cap

    [Header("Drain")]
    public float drainPerSecond = 1f;         // 1 oxygen per second

    [Header("Quota (Map 1 Default)")]
    public int quotaTanksRequired = 5;

    [Header("Quota (Map Overrides)")]
    public int map2QuotaTanksRequired = 8;
    public int map3QuotaTanksRequired = 10;

    [Header("Start Oxygen Bonus (seconds)")]
    public float map2StartOxygenBonusSeconds = 120f;
    public float map3StartOxygenBonusSeconds = 180f;

    [Header("Scene Name Mapping")]
    public string map2SceneName = "PlayerSceneLevel2";
    public string map3SceneName = "PlayerSceneLevel3";

    [Header("Tank Value")]
    public float tankAddSeconds = 30f;        // each tank adds 30 seconds
}
