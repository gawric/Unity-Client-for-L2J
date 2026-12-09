using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Applies AActor.L2GameEvent and AEmitter.ZoneRenderState visibility rules to a map Emitter.
/// CastleGood (3) is visible only in castle state 1; CastleEvil (4) only in state 2.
/// Event and zone requirements are combined; zone state zero is the neutral bit-0 state.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class L2MapEventEffect : MonoBehaviour
{
    public const int Show = 1;
    public const int Play = 2;
    public const int CastleGoodEffectShow = 3;
    public const int CastleEvilEffectShow = 4;

    [Serializable]
    public struct Binding
    {
        public int EventId;
        public int EventCmd;
    }

    static readonly Dictionary<int, bool> EventStates = new Dictionary<int, bool>();
    static readonly Dictionary<int, int> CastleStates = new Dictionary<int, int>();
    static readonly List<L2MapEventEffect> Instances = new List<L2MapEventEffect>();

    [SerializeField] Binding[] _bindings = Array.Empty<Binding>();
    [SerializeField] int[] _zoneRenderStates = Array.Empty<int>();

    int _zoneRenderState;
    bool _hasApplied;
    bool _visible = true;

    public bool IsVisible => _visible;
    public Binding[] Bindings => _bindings != null ? (Binding[])_bindings.Clone() : Array.Empty<Binding>();
    public int[] ZoneRenderStates => _zoneRenderStates != null
        ? (int[])_zoneRenderStates.Clone() : Array.Empty<int>();

    public void Configure(Binding[] bindings, int[] zoneRenderStates)
    {
        _bindings = bindings != null ? (Binding[])bindings.Clone() : Array.Empty<Binding>();
        _zoneRenderStates = zoneRenderStates != null
            ? (int[])zoneRenderStates.Clone() : Array.Empty<int>();
        _zoneRenderState = 0;
        _hasApplied = false;
        Apply();
    }

    /// <summary>Sets the zero-based ZoneInfo render-state index for this actor.</summary>
    public void SetZoneRenderState(int stateIndex)
    {
        _zoneRenderState = stateIndex;
        Apply();
    }

    /// <summary>UGameEngine.L2EventTrigger: LEC_Show uses the packet's On value.</summary>
    public static void SetEventState(int eventId, bool on)
    {
        EventStates[eventId] = on;
        ApplyAll();
    }

    /// <summary>ExCastleState: 1 enables Good, 2 enables Evil, other values enable neither.</summary>
    public static void SetCastleEventState(int eventId, int state)
    {
        CastleStates[eventId] = state;
        ApplyAll();
    }

    public static void ResetEventStates()
    {
        EventStates.Clear();
        CastleStates.Clear();
        // ZoneState is owned by L2ZoneStateController and must survive event packet resets.
        ApplyAll();
    }

    static void ApplyAll()
    {
        // OnEnable/OnDisable can mutate the list while a scene is being closed.
        for (int i = Instances.Count - 1; i >= 0; i--)
        {
            L2MapEventEffect instance = Instances[i];
            if (instance != null)
                instance.Apply();
        }
    }

    void Awake()
    {
        Apply();
    }

    void OnEnable()
    {
        if (!Instances.Contains(this))
            Instances.Add(this);
        Apply();
    }

    void OnDisable()
    {
        Instances.Remove(this);
    }

    void Apply()
    {
        bool visible = EvaluateVisibility();
        bool becameVisible = _hasApplied && visible && !_visible;
        if (_hasApplied && visible == _visible)
            return;

        _visible = visible;
        _hasApplied = true;
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(visible);
            if (becameVisible && Application.isPlaying)
                L2MapEffectBootstrap.EnsureStarted(child);
        }
    }

    bool EvaluateVisibility()
    {
        bool visible = ZoneStateVisible();
        if (_bindings == null)
            return visible;

        for (int i = 0; i < _bindings.Length; i++)
        {
            Binding binding = _bindings[i];
            switch (binding.EventCmd)
            {
                case Show:
                    visible &= !EventStates.TryGetValue(binding.EventId, out bool on) || on;
                    break;
                case CastleGoodEffectShow:
                    visible &= CastleStates.TryGetValue(binding.EventId, out int goodState) && goodState == 1;
                    break;
                case CastleEvilEffectShow:
                    visible &= CastleStates.TryGetValue(binding.EventId, out int evilState) && evilState == 2;
                    break;
                // LEC_Play is a playback trigger, not a persistent visibility state.
            }
        }
        return visible;
    }

    bool ZoneStateVisible()
    {
        return IsZoneStateVisible(_zoneRenderStates, _zoneRenderState);
    }

    /// <summary>Shared AEmitter/AStaticMeshActor zone mask, using a zero-based current state.</summary>
    public static bool IsZoneStateVisible(int[] zoneRenderStates, int stateIndex)
    {
        int allowedMask = 0;
        if (zoneRenderStates != null)
        {
            foreach (int state in zoneRenderStates)
            {
                // Native GetZoneRenderState returns zero immediately for an unrestricted entry.
                if (state == 0)
                    return true;
                if (state >= 1 && state <= 10)
                    allowedMask |= 1 << (state - 1);
            }
        }
        if (allowedMask == 0)
            return true;

        int currentMask = stateIndex >= 0 && stateIndex < 10 ? 1 << stateIndex : 0;
        return (allowedMask & currentMask) != 0;
    }
}
