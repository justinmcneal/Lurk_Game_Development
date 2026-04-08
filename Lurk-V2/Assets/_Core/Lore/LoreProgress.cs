using UnityEngine;

public static class LoreProgress
{
    private const string DiscoveredPrefix = "lore.discovered.";
    private const string ReadCountPrefix = "lore.readcount.";

    public static bool IsDiscovered(string pageId)
    {
        if (string.IsNullOrWhiteSpace(pageId))
            return false;

        return PlayerPrefs.GetInt(DiscoveredPrefix + pageId, 0) == 1;
    }

    public static int GetReadCount(string pageId)
    {
        if (string.IsNullOrWhiteSpace(pageId))
            return 0;

        return PlayerPrefs.GetInt(ReadCountPrefix + pageId, 0);
    }

    public static int IncrementReadCount(string pageId)
    {
        if (string.IsNullOrWhiteSpace(pageId))
            return 0;

        int nextCount = GetReadCount(pageId) + 1;
        PlayerPrefs.SetInt(ReadCountPrefix + pageId, nextCount);
        PlayerPrefs.Save();
        return nextCount;
    }

    public static bool MarkDiscovered(string pageId)
    {
        if (string.IsNullOrWhiteSpace(pageId))
            return false;

        bool wasAlreadyDiscovered = IsDiscovered(pageId);
        if (!wasAlreadyDiscovered)
        {
            PlayerPrefs.SetInt(DiscoveredPrefix + pageId, 1);
            PlayerPrefs.Save();
        }

        return !wasAlreadyDiscovered;
    }
}
