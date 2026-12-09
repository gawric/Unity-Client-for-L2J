using System;
using System.Collections.Generic;
using UnityEngine;

public enum L2CastleEventState
{
    Neutral = 0,
    Good = 1,
    Evil = 2
}

[Serializable]
public sealed class L2CastleStateValue
{
    public int eventId;
    public L2CastleEventState state;

    public L2CastleStateValue() { }

    public L2CastleStateValue(int eventId, L2CastleEventState state)
    {
        this.eventId = eventId;
        this.state = state;
    }
}

/// <summary>Maintains independent ExCastleState values for authored Good/Evil effect bindings.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class L2CastleStateController : L2MapStateControllerBase
{
    [SerializeField] List<L2CastleStateValue> _castleStates = new List<L2CastleStateValue>();

    public L2CastleStateValue[] CastleStates => _castleStates != null
        ? _castleStates.ToArray() : Array.Empty<L2CastleStateValue>();

    public int[] AvailableEventIds()
    {
        var ids = new HashSet<int>();
        CollectAuthoredEventIds(ids);
        var result = new int[ids.Count];
        ids.CopyTo(result);
        Array.Sort(result);
        return result;
    }

    public L2CastleEventState GetCastleState(int eventId)
    {
        if (_castleStates != null)
        {
            foreach (L2CastleStateValue entry in _castleStates)
            {
                if (entry != null && entry.eventId == eventId)
                    return entry.state;
            }
        }
        return L2CastleEventState.Neutral;
    }

    public void SetCastleState(int eventId, L2CastleEventState state)
    {
        if (eventId < 0)
            throw new ArgumentOutOfRangeException(nameof(eventId), "Castle EventId cannot be negative.");
        if (!Enum.IsDefined(typeof(L2CastleEventState), state))
            throw new ArgumentOutOfRangeException(nameof(state), "Unknown castle event state.");

        Store(eventId, state);
        L2MapEventEffect.SetCastleEventState(eventId, (int)state);
    }

    public override void ApplyState()
    {
        var ids = new HashSet<int>();
        CollectAuthoredEventIds(ids);
        CollectStoredEventIds(ids);
        foreach (int eventId in ids)
            L2MapEventEffect.SetCastleEventState(eventId, (int)GetCastleState(eventId));
    }

    public override void ResetState()
    {
        var ids = new HashSet<int>();
        CollectAuthoredEventIds(ids);
        CollectStoredEventIds(ids);
        if (_castleStates != null)
            _castleStates.Clear();
        foreach (int eventId in ids)
            L2MapEventEffect.SetCastleEventState(eventId, (int)L2CastleEventState.Neutral);
    }

    void CollectAuthoredEventIds(HashSet<int> ids)
    {
        if (_actors == null)
            return;
        foreach (L2MapStateActor actor in _actors)
        {
            if (actor == null)
                continue;
            L2MapEventEffect effect = actor.GetComponent<L2MapEventEffect>();
            if (effect == null)
                continue;
            foreach (L2MapEventEffect.Binding binding in effect.Bindings)
            {
                if (binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow
                    || binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow)
                {
                    ids.Add(binding.EventId);
                }
            }
        }
    }

    void CollectStoredEventIds(HashSet<int> ids)
    {
        if (_castleStates == null)
            return;
        foreach (L2CastleStateValue entry in _castleStates)
        {
            if (entry != null)
                ids.Add(entry.eventId);
        }
    }

    void Store(int eventId, L2CastleEventState state)
    {
        if (_castleStates == null)
            _castleStates = new List<L2CastleStateValue>();
        foreach (L2CastleStateValue entry in _castleStates)
        {
            if (entry != null && entry.eventId == eventId)
            {
                entry.state = state;
                return;
            }
        }
        _castleStates.Add(new L2CastleStateValue(eventId, state));
    }
}
