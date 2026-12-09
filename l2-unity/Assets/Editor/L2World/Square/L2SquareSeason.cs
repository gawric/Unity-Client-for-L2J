#if UNITY_EDITOR
using System;

/// <summary>One seasonal selection shared by map effects and StaticMeshActors.</summary>
public static class L2SquareSeason {
    public const string GiranSummer = "05_Summer";

    public static string SelectedGroup(string dataFile) {
        string normalized = (dataFile ?? string.Empty).Replace('\\', '/');
        string[] segments = normalized.Split('/');
        for (int i = segments.Length - 2; i >= 0; i--) {
            if (string.Equals(segments[i], "22_22", StringComparison.OrdinalIgnoreCase)) {
                return GiranSummer;
            }
        }
        return string.Empty;
    }

    public static bool ShouldSkip(string group, string selectedGroup) {
        if (string.IsNullOrWhiteSpace(group) || string.IsNullOrEmpty(selectedGroup)) {
            return false;
        }
        bool hasExclusiveGroup = false;
        bool hasSelectedGroup = false;
        foreach (string value in group.Split(',')) {
            string token = value.Trim();
            if (string.Equals(token, selectedGroup, StringComparison.OrdinalIgnoreCase)) {
                hasSelectedGroup = true;
            }
            if (string.Equals(token, "03_Winter", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(token, "04_Spring", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(token, "05_Summer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(token, "02_Anniversary", StringComparison.OrdinalIgnoreCase)
                    // Legacy Giran snow volume uses this state instead of 03_Winter.
                    || string.Equals(token, "03&05_State", StringComparison.OrdinalIgnoreCase)) {
                hasExclusiveGroup = true;
            }
        }
        return hasExclusiveGroup && !hasSelectedGroup;
    }
}
#endif
