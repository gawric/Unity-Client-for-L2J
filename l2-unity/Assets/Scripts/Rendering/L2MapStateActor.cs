using System;
using UnityEngine;

public enum L2MapStateActorKind
{
    StaticMesh,
    Effect
}

/// <summary>
/// Authored state inputs for one map actor. Season and zone visibility are combined,
/// while L2MapEventEffect continues to combine zone and L2GameEvent visibility for effects.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2MapStateActor : MonoBehaviour
{
    [SerializeField] int _sourceRef;
    [SerializeField] int _zoneRef;
    [SerializeField] L2MapStateActorKind _kind;
    [SerializeField] string _group = string.Empty;
    [SerializeField] int[] _zoneRenderStates = Array.Empty<int>();
    [SerializeField] int _currentZoneState;
    [SerializeField] bool _seasonVisible = true;
    [SerializeField] bool _zoneVisible = true;

    L2MapEventEffect _eventEffect;

    public int SourceRef => _sourceRef;
    public int ZoneRef => _zoneRef;
    public L2MapStateActorKind Kind => _kind;
    public string Group => _group;
    public int CurrentZoneState => _currentZoneState;
    public bool SeasonVisible => _seasonVisible;
    public bool ZoneVisible => _zoneVisible;
    public int[] ZoneRenderStates => _zoneRenderStates != null
        ? (int[])_zoneRenderStates.Clone() : Array.Empty<int>();

    public void Configure(int sourceRef, int zoneRef, L2MapStateActorKind kind,
        string group, int[] zoneRenderStates)
    {
        _sourceRef = sourceRef;
        _zoneRef = zoneRef;
        _kind = kind;
        _group = group ?? string.Empty;
        _zoneRenderStates = zoneRenderStates != null
            ? (int[])zoneRenderStates.Clone() : Array.Empty<int>();
        _currentZoneState = 0;
        _seasonVisible = true;
        _zoneVisible = L2MapEventEffect.IsZoneStateVisible(_zoneRenderStates, 0);
        _eventEffect = GetComponent<L2MapEventEffect>();
        // The builder finishes the complete actor before the composition root applies state.
    }

    public void SetSeason(string selectedSeason)
    {
        _seasonVisible = L2MapSeasonRules.IsVisible(_group, selectedSeason);
        ApplyActivity();
    }

    /// <summary>Sets the zero-based ZoneInfo render-state index for this actor.</summary>
    public void SetZoneRenderState(int stateIndex)
    {
        if (stateIndex < 0 || stateIndex >= 10)
            throw new ArgumentOutOfRangeException(nameof(stateIndex), "Zone state must be in [0, 9].");

        _currentZoneState = stateIndex;
        _zoneVisible = L2MapEventEffect.IsZoneStateVisible(_zoneRenderStates, stateIndex);
        if (_eventEffect == null)
            _eventEffect = GetComponent<L2MapEventEffect>();
        if (_eventEffect != null)
            _eventEffect.SetZoneRenderState(stateIndex);
        ApplyActivity();
    }

    void ApplyActivity()
    {
        bool visible = _seasonVisible && _zoneVisible;
        bool wasActive = gameObject.activeSelf;
        if (wasActive == visible)
            return;

        ParticleGroupV2[] groups = _kind == L2MapStateActorKind.Effect
            ? GetComponentsInChildren<ParticleGroupV2>(true)
            : null;

        // CPU Spray/Independent slots can live in world space outside this actor.
        // Stop and restore them before disabling the hierarchy, otherwise their
        // last rendered particles remain in the scene after a season transition.
        if (!visible && groups != null)
        {
            foreach (ParticleGroupV2 group in groups)
            {
                if (group != null)
                    group.SetMapStateVisible(false);
            }
        }

        gameObject.SetActive(visible);
        if (!visible || groups == null)
            return;

        foreach (ParticleGroupV2 group in groups)
        {
            if (group == null)
                continue;
            group.SetMapStateVisible(true);
            if (Application.isPlaying)
                L2MapEffectBootstrap.EnsureStarted(group);
        }
    }
}
