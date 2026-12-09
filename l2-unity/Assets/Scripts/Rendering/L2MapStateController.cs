using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class L2MapStateSnapshot
{
    public string mapId;
    // Null leaves the current season unchanged; an empty string selects the unfiltered default.
    public string season;
    public bool resetUnspecifiedZones;
    public L2ZoneStateValue[] zoneStates;
    public bool resetUnspecifiedCastles;
    public L2CastleStateValue[] castleStates;
}

/// <summary>
/// Per-map composition root and future server-packet entry point.
/// Local editor controls and network updates use the same public methods.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class L2MapStateController : MonoBehaviour
{
    [SerializeField] string _mapId;
    [HideInInspector, SerializeField] L2MapStateActor[] _actors = Array.Empty<L2MapStateActor>();
    [HideInInspector, SerializeField] L2SeasonStateController _seasonController;
    [HideInInspector, SerializeField] L2ZoneStateController _zoneController;
    [HideInInspector, SerializeField] L2CastleStateController _castleController;

    public string MapId => _mapId;
    public int ActorCount => _actors != null ? _actors.Length : 0;
    public L2MapStateActor[] Actors => _actors;
    public IL2MapStateController SeasonController => _seasonController;
    public IL2MapStateController ZoneController => _zoneController;
    public IL2MapStateController CastleController => _castleController;
    public string SelectedSeason => _seasonController != null
        ? _seasonController.SelectedSeason : L2MapSeasonRules.Default;

    public static L2MapStateController Create(string mapId, Scene scene,
        L2MapStateActor[] actors, string defaultSeason)
    {
        var root = new GameObject("L2 Map State (" + mapId + ")");
        SceneManager.MoveGameObjectToScene(root, scene);
        L2SeasonStateController season = root.AddComponent<L2SeasonStateController>();
        L2ZoneStateController zones = root.AddComponent<L2ZoneStateController>();
        L2CastleStateController castles = root.AddComponent<L2CastleStateController>();
        L2MapStateController controller = root.AddComponent<L2MapStateController>();
        controller.Configure(mapId, actors, defaultSeason, season, zones, castles);
        return controller;
    }

    public void Configure(string mapId, L2MapStateActor[] actors, string defaultSeason,
        L2SeasonStateController seasonController = null, L2ZoneStateController zoneController = null,
        L2CastleStateController castleController = null)
    {
        _mapId = mapId ?? string.Empty;
        _actors = actors ?? Array.Empty<L2MapStateActor>();
        _seasonController = seasonController != null
            ? seasonController : GetComponent<L2SeasonStateController>();
        _zoneController = zoneController != null
            ? zoneController : GetComponent<L2ZoneStateController>();
        _castleController = castleController != null
            ? castleController : GetComponent<L2CastleStateController>();
        if (_seasonController == null)
            _seasonController = gameObject.AddComponent<L2SeasonStateController>();
        if (_zoneController == null)
            _zoneController = gameObject.AddComponent<L2ZoneStateController>();
        if (_castleController == null)
            _castleController = gameObject.AddComponent<L2CastleStateController>();

        // Explicit dependency injection: no controller searches other loaded map squares.
        _seasonController.Initialize(_actors);
        _zoneController.Initialize(_actors);
        _castleController.Initialize(_actors);
        _seasonController.SetSeason(defaultSeason ?? L2MapSeasonRules.Default);
        _zoneController.ResetState();
        _castleController.ResetState();
    }

    void OnEnable()
    {
        if (_actors == null || _actors.Length == 0)
            return;
        if (_seasonController == null)
            _seasonController = GetComponent<L2SeasonStateController>();
        if (_zoneController == null)
            _zoneController = GetComponent<L2ZoneStateController>();
        _castleController = EnsureCastleController();
        if (_seasonController != null)
        {
            _seasonController.Initialize(_actors);
            _seasonController.ApplyState();
        }
        if (_zoneController != null)
        {
            _zoneController.Initialize(_actors);
            _zoneController.ApplyState();
        }
        _castleController.Initialize(_actors);
        _castleController.ApplyState();
    }

    public void SetSeason(string selectedSeason)
    {
        _seasonController.SetSeason(selectedSeason);
    }

    public void SetZoneState(int zoneRef, int stateIndex)
    {
        _zoneController.SetZoneState(zoneRef, stateIndex);
    }

    public void SetAllZoneStates(int stateIndex)
    {
        _zoneController.SetAllZoneStates(stateIndex);
    }

    public void ResetZoneStates()
    {
        _zoneController.ResetState();
    }

    public void SetCastleState(int eventId, L2CastleEventState state)
    {
        EnsureCastleController().SetCastleState(eventId, state);
    }

    public L2CastleEventState GetCastleState(int eventId)
    {
        return EnsureCastleController().GetCastleState(eventId);
    }

    public void ResetCastleStates()
    {
        L2CastleStateController castles = EnsureCastleController();
        castles.Initialize(_actors);
        castles.ResetState();
    }

    /// <summary>Future network adapters translate their packet into this map-local snapshot.</summary>
    public void ApplyServerState(L2MapStateSnapshot snapshot)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        if (!string.IsNullOrEmpty(snapshot.mapId)
            && !string.Equals(snapshot.mapId, _mapId, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Snapshot belongs to " + snapshot.mapId
                + ", not " + _mapId, nameof(snapshot));
        }

        if (snapshot.season != null)
            SetSeason(snapshot.season);
        if (snapshot.resetUnspecifiedZones)
            ResetZoneStates();
        if (snapshot.zoneStates != null)
        {
            foreach (L2ZoneStateValue zone in snapshot.zoneStates)
            {
                if (zone != null)
                    SetZoneState(zone.zoneRef, zone.stateIndex);
            }
        }
        if (snapshot.resetUnspecifiedCastles)
            ResetCastleStates();
        if (snapshot.castleStates != null)
        {
            foreach (L2CastleStateValue castle in snapshot.castleStates)
            {
                if (castle != null)
                    SetCastleState(castle.eventId, castle.state);
            }
        }
    }

    public int[] AvailableZoneRefs()
    {
        var result = new List<int>();
        var seen = new HashSet<int>();
        if (_actors != null)
        {
            foreach (L2MapStateActor actor in _actors)
            {
                if (actor != null && actor.ZoneRef > 0 && actor.ZoneRenderStates.Length > 0
                    && seen.Add(actor.ZoneRef))
                {
                    result.Add(actor.ZoneRef);
                }
            }
        }
        result.Sort();
        return result.ToArray();
    }

    public int[] AvailableCastleEventIds()
    {
        L2CastleStateController castles = EnsureCastleController();
        castles.Initialize(_actors);
        return castles.AvailableEventIds();
    }

    L2CastleStateController EnsureCastleController()
    {
        if (_castleController == null)
            _castleController = GetComponent<L2CastleStateController>();
        if (_castleController == null)
            _castleController = gameObject.AddComponent<L2CastleStateController>();
        return _castleController;
    }
}
