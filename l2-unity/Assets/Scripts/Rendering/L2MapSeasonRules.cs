using System;

/// <summary>Original AActor.Group season tokens shared by the editor builder and runtime controllers.</summary>
public static class L2MapSeasonRules
{
    public const string Default = "";
    public const string Winter = "03_Winter";
    public const string Spring = "04_Spring";
    public const string Summer = "05_Summer";
    public const string Anniversary = "02_Anniversary";

    public static readonly string[] Supported = { Default, Winter, Spring, Summer, Anniversary };

    public static bool IsSupported(string season)
    {
        foreach (string value in Supported)
        {
            if (string.Equals(value, season ?? Default, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsVisible(string group, string selectedSeason)
    {
        if (string.IsNullOrWhiteSpace(group) || string.IsNullOrEmpty(selectedSeason))
            return true;

        bool hasExclusiveGroup = false;
        bool hasSelectedGroup = false;
        foreach (string value in group.Split(','))
        {
            string token = value.Trim();
            if (string.Equals(token, selectedSeason, StringComparison.OrdinalIgnoreCase))
                hasSelectedGroup = true;

            if (string.Equals(token, Winter, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, Spring, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, Summer, StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, Anniversary, StringComparison.OrdinalIgnoreCase))
            {
                hasExclusiveGroup = true;
            }
            else if (string.Equals(token, "03&05_State", StringComparison.OrdinalIgnoreCase))
            {
                // Giran's legacy snow volume uses this combined state instead of 03_Winter.
                hasExclusiveGroup = true;
                if (string.Equals(selectedSeason, Winter, StringComparison.OrdinalIgnoreCase))
                    hasSelectedGroup = true;
            }
        }
        return !hasExclusiveGroup || hasSelectedGroup;
    }
}
