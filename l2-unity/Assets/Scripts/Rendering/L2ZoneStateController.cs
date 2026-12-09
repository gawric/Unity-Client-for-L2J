using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class L2ZoneStateValue
{
    public int zoneRef;
    public int stateIndex;

    public L2ZoneStateValue() { }

    public L2ZoneStateValue(int zoneRef, int stateIndex)
    {
        this.zoneRef = zoneRef;
        this.stateIndex = stateIndex;
    }
}

/// <summary>Maintains an independent zero-based render-state index for each authored ZoneInfo.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class L2ZoneStateController : L2MapStateControllerBase
{
    [SerializeField] List<L2ZoneStateValue> _zoneStates = new List<L2ZoneStateValue>();

    public L2ZoneStateValue[] ZoneStates => _zoneStates != null
        ? _zoneStates.ToArray() : Array.Empty<L2ZoneStateValue>();

    public int GetZoneState(int zoneRef)
    {
        if (_zoneStates != null)
        {
            foreach (L2ZoneStateValue entry in _zoneStates)
            {
                if (entry != null && entry.zoneRef == zoneRef)
                    return entry.stateIndex;
            }
        }
        return 0;
    }

    public void SetZoneState(int zoneRef, int stateIndex)
    {
        if (zoneRef <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoneRef), "ZoneRef must be a positive export reference.");
        ValidateState(stateIndex);
        Store(zoneRef, stateIndex);
        if (_actors == null)
            return;
        foreach (L2MapStateActor actor in _actors)
        {
            if (actor != null && actor.ZoneRef == zoneRef)
                actor.SetZoneRenderState(stateIndex);
        }
    }

    /// <summary>Editor/diagnostic override. Server updates should normally target one ZoneInfo.</summary>
    public void SetAllZoneStates(int stateIndex)
    {
        ValidateState(stateIndex);
        if (_actors == null)
            return;
        var touched = new HashSet<int>();
        foreach (L2MapStateActor actor in _actors)
        {
            if (actor == null)
                continue;
            actor.SetZoneRenderState(stateIndex);
            if (actor.ZoneRef > 0)
                touched.Add(actor.ZoneRef);
        }
        foreach (int zoneRef in touched)
            Store(zoneRef, stateIndex);
    }

    public override void ApplyState()
    {
        if (_actors == null)
            return;
        foreach (L2MapStateActor actor in _actors)
        {
            if (actor != null)
                actor.SetZoneRenderState(actor.ZoneRef > 0 ? GetZoneState(actor.ZoneRef) : 0);
        }
    }

    public override void ResetState()
    {
        if (_zoneStates != null)
            _zoneStates.Clear();
        SetAllZoneStates(0);
    }

    void Store(int zoneRef, int stateIndex)
    {
        if (_zoneStates == null)
            _zoneStates = new List<L2ZoneStateValue>();
        foreach (L2ZoneStateValue entry in _zoneStates)
        {
            if (entry != null && entry.zoneRef == zoneRef)
            {
                entry.stateIndex = stateIndex;
                return;
            }
        }
        _zoneStates.Add(new L2ZoneStateValue(zoneRef, stateIndex));
    }

    static void ValidateState(int stateIndex)
    {
        if (stateIndex < 0 || stateIndex >= 10)
            throw new ArgumentOutOfRangeException(nameof(stateIndex), "Zone state must be in [0, 9].");
    }
}
