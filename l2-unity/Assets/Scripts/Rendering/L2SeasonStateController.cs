using System;
using UnityEngine;

/// <summary>Applies the selected original season token to StaticMeshes and effect actors.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class L2SeasonStateController : L2MapStateControllerBase
{
    [SerializeField] string _selectedSeason = L2MapSeasonRules.Default;

    public string SelectedSeason => _selectedSeason;

    public void SetSeason(string selectedSeason)
    {
        selectedSeason = selectedSeason ?? L2MapSeasonRules.Default;
        if (!L2MapSeasonRules.IsSupported(selectedSeason))
            throw new ArgumentException("Unsupported map season: " + selectedSeason, nameof(selectedSeason));
        _selectedSeason = selectedSeason;
        ApplyState();
    }

    public override void ApplyState()
    {
        if (_actors == null)
            return;
        foreach (L2MapStateActor actor in _actors)
        {
            if (actor != null)
                actor.SetSeason(_selectedSeason);
        }
    }

    public override void ResetState()
    {
        SetSeason(L2MapSeasonRules.Default);
    }
}
