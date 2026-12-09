#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Deterministic validation of retained actors, season filtering and per-zone transitions.</summary>
public static class L2MapStateValidation
{
    [MenuItem("Tools/L2 World/Map State/Validate open scene")]
    public static void ValidateOpenScene()
    {
        Validate(null);
    }

    /// <summary>CLI: -executeMethod L2MapStateValidation.RunFromArgs -l2Map 22_22</summary>
    public static void RunFromArgs()
    {
        string map = "22_22";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "-l2Map")
                map = args[i + 1];
        }
        try
        {
            Validate(map);
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    static void Validate(string map)
    {
        if (!string.IsNullOrEmpty(map))
            EditorSceneManager.OpenScene("Assets/Resources/Scenes/" + map + ".unity", OpenSceneMode.Single);

        L2MapStateController[] controllers = UnityEngine.Object.FindObjectsByType<L2MapStateController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (controllers.Length != 1)
            throw new InvalidOperationException("Expected exactly one L2MapStateController, found " + controllers.Length);
        L2MapStateController controller = controllers[0];

        int staticMeshes = 0;
        int effects = 0;
        foreach (L2MapStateActor actor in controller.Actors)
        {
            if (actor.Kind == L2MapStateActorKind.StaticMesh)
                staticMeshes++;
            else
                effects++;
        }
        if (staticMeshes == 0 && effects == 0)
            throw new InvalidOperationException("The map-state controller has no actors");
        if (map == "22_22" && (staticMeshes != 3475 || effects != 469))
            throw new InvalidOperationException("Giran must retain 3475 StaticMeshes and 469 effect actors, actual="
                + staticMeshes + "/" + effects);

        int transitions = 0;
        foreach (string season in L2MapSeasonRules.Supported)
        {
            controller.SetSeason(season);
            controller.ResetZoneStates();
            int visibleStaticMeshes = 0;
            foreach (L2MapStateActor actor in controller.Actors)
            {
                bool expected = L2MapSeasonRules.IsVisible(actor.Group, season)
                    && L2MapEventEffect.IsZoneStateVisible(actor.ZoneRenderStates, 0);
                CheckActivity(actor, expected, "season=" + season + ", neutral zone");
                if (actor.Kind == L2MapStateActorKind.StaticMesh && actor.gameObject.activeSelf)
                    visibleStaticMeshes++;
                transitions++;
            }
            if (map == "22_22" && season == L2MapSeasonRules.Summer && visibleStaticMeshes != 2932)
                throw new InvalidOperationException("Giran neutral summer must show 2932 StaticMeshes, actual="
                    + visibleStaticMeshes);
        }

        foreach (int zoneRef in controller.AvailableZoneRefs())
        {
            for (int state = 0; state < 10; state++)
            {
                controller.SetZoneState(zoneRef, state);
                foreach (L2MapStateActor actor in controller.Actors)
                {
                    if (actor.ZoneRef != zoneRef)
                        continue;
                    bool expected = actor.SeasonVisible
                        && L2MapEventEffect.IsZoneStateVisible(actor.ZoneRenderStates, state);
                    CheckActivity(actor, expected, "zoneRef=" + zoneRef + ", state=" + state);
                    transitions++;
                }
            }
            controller.ResetZoneStates();
        }

        int castleTransitions = CheckCastleTransitions(controller, map);

        int[] zones = controller.AvailableZoneRefs();
        if (zones.Length > 0)
        {
            controller.ApplyServerState(new L2MapStateSnapshot {
                mapId = map,
                season = map == "22_22" ? L2MapSeasonRules.Summer : L2MapSeasonRules.Default,
                resetUnspecifiedZones = true,
                zoneStates = new[] { new L2ZoneStateValue(zones[0], 4) }
            });
            if (controller.ZoneController is L2ZoneStateController zoneController
                && zoneController.GetZoneState(zones[0]) != 4)
            {
                throw new InvalidOperationException("ApplyServerState did not store the zone transition");
            }
        }

        if (map == "22_22")
        {
            controller.SetSeason(L2MapSeasonRules.Summer);
            controller.SetAllZoneStates(4);
            int summerState4 = 0;
            foreach (L2MapStateActor actor in controller.Actors)
            {
                if (actor.Kind == L2MapStateActorKind.StaticMesh && actor.gameObject.activeSelf)
                    summerState4++;
            }
            if (summerState4 != 3117)
                throw new InvalidOperationException("Giran summer + zone index 4 must show 3117 StaticMeshes, actual="
                    + summerState4);

            L2MapEventEffect[] eventEffects = UnityEngine.Object.FindObjectsByType<L2MapEventEffect>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            var visibilityBeforeReset = new bool[eventEffects.Length];
            for (int i = 0; i < eventEffects.Length; i++)
                visibilityBeforeReset[i] = eventEffects[i].IsVisible;
            L2MapEventEffect.ResetEventStates();
            for (int i = 0; i < eventEffects.Length; i++)
            {
                if (eventEffects[i].IsVisible != visibilityBeforeReset[i])
                    throw new InvalidOperationException(eventEffects[i].name
                        + " changed ZoneState visibility during ResetEventStates");
            }
        }

        controller.SetSeason(map == "22_22" ? L2MapSeasonRules.Summer : L2MapSeasonRules.Default);
        controller.ResetZoneStates();
        Debug.Log("L2_MAP_STATE_CHECK map=" + (map ?? "open") + " actors=" + controller.ActorCount
            + " staticMeshes=" + staticMeshes + " effects=" + effects
            + " zoneRefs=" + controller.AvailableZoneRefs().Length
            + " transitions=" + transitions + " castleTransitions=" + castleTransitions
            + " failures=0");
    }

    static int CheckCastleTransitions(L2MapStateController controller, string map)
    {
        int[] eventIds = controller.AvailableCastleEventIds();
        if (map == "22_22" && (eventIds.Length != 1 || eventIds[0] != 3))
            throw new InvalidOperationException("Giran must expose only castle EventId=3");

        controller.ResetZoneStates();
        L2MapEventEffect[] effects = UnityEngine.Object.FindObjectsByType<L2MapEventEffect>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        var states = new[] {
            L2CastleEventState.Neutral,
            L2CastleEventState.Good,
            L2CastleEventState.Evil
        };
        int transitions = 0;
        foreach (int eventId in eventIds)
        {
            foreach (L2CastleEventState state in states)
            {
                controller.SetCastleState(eventId, state);
                int visibleGood = 0;
                int visibleEvil = 0;
                foreach (L2MapEventEffect effect in effects)
                {
                    L2MapEventEffect.Binding[] bindings = effect.Bindings;
                    bool hasCastleBinding = false;
                    bool hasGood = false;
                    bool hasEvil = false;
                    bool eventsVisible = true;
                    foreach (L2MapEventEffect.Binding binding in bindings)
                    {
                        L2CastleEventState boundState = controller.GetCastleState(binding.EventId);
                        if (binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow)
                        {
                            hasCastleBinding = true;
                            hasGood = true;
                            eventsVisible &= boundState == L2CastleEventState.Good;
                        }
                        else if (binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow)
                        {
                            hasCastleBinding = true;
                            hasEvil = true;
                            eventsVisible &= boundState == L2CastleEventState.Evil;
                        }
                    }
                    if (!hasCastleBinding)
                        continue;

                    bool expected = eventsVisible
                        && L2MapEventEffect.IsZoneStateVisible(effect.ZoneRenderStates, 0);
                    if (effect.IsVisible != expected)
                        throw new InvalidOperationException(effect.name + " wrong castle visibility at "
                            + eventId + "/" + state);
                    foreach (UnityEngine.Transform child in effect.transform)
                    {
                        if (child.gameObject.activeSelf != expected)
                            throw new InvalidOperationException(effect.name + "/" + child.name
                                + " wrong castle child state at " + eventId + "/" + state);
                    }
                    if (expected && hasGood)
                        visibleGood++;
                    if (expected && hasEvil)
                        visibleEvil++;
                    transitions++;
                }

                if (map == "22_22" && eventId == 3)
                {
                    int expectedGood = state == L2CastleEventState.Good ? 10 : 0;
                    int expectedEvil = state == L2CastleEventState.Evil ? 11 : 0;
                    if (visibleGood != expectedGood || visibleEvil != expectedEvil)
                        throw new InvalidOperationException("Giran castle state " + state
                            + " must show Good/Evil=" + expectedGood + "/" + expectedEvil
                            + ", actual=" + visibleGood + "/" + visibleEvil);
                }
            }
        }

        if (eventIds.Length > 0)
        {
            controller.ApplyServerState(new L2MapStateSnapshot {
                mapId = map,
                resetUnspecifiedCastles = true,
                castleStates = new[] {
                    new L2CastleStateValue(eventIds[0], L2CastleEventState.Good)
                }
            });
            if (controller.GetCastleState(eventIds[0]) != L2CastleEventState.Good)
                throw new InvalidOperationException("ApplyServerState did not store the castle transition");
        }
        controller.ResetCastleStates();
        return transitions;
    }

    static void CheckActivity(L2MapStateActor actor, bool expected, string context)
    {
        if (actor.gameObject.activeSelf != expected)
            throw new InvalidOperationException(actor.name + " activeSelf=" + actor.gameObject.activeSelf
                + ", expected=" + expected + " at " + context);
    }
}
#endif
