#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Real Play-mode validation of particle slots, including Spray/Independent slots
/// that may have been detached from their source actor before a state transition.
/// State survives the Play-mode domain reload through SessionState.
/// </summary>
[InitializeOnLoad]
public static class L2MapStatePlayValidation
{
    const string MapKey = "L2MapStatePlayValidation.Map";
    const string StageKey = "L2MapStatePlayValidation.Stage";
    const string FramesKey = "L2MapStatePlayValidation.Frames";

    static readonly List<L2MapStateActor> SeasonActors = new List<L2MapStateActor>();
    static readonly List<ParticleGroupV2> SeasonGroups = new List<ParticleGroupV2>();
    static readonly List<Renderer> SeasonRenderers = new List<Renderer>();
    static readonly List<ParticleGroupV2> ZoneGroups = new List<ParticleGroupV2>();
    static readonly List<Renderer> ZoneRenderers = new List<Renderer>();

    static L2MapStateActor _zoneActor;
    static int _zoneRef;
    static int _hiddenZoneState;
    static int _visibleZoneState;
    static int _seasonActiveSlotsBeforeHide;
    static int _zoneActiveSlotsBeforeHide;
    static int _zoneDetachedSlotsBeforeHide;
    static int _seasonRestartedGroups;
    static int _zoneRestartedGroups;

    static L2MapStatePlayValidation()
    {
        EditorApplication.update += Poll;
    }

    /// <summary>CLI: -executeMethod L2MapStatePlayValidation.RunFromArgs -l2Map 22_22 (without -quit).</summary>
    public static void RunFromArgs()
    {
        string map = "22_22";
        foreach (string arg in Environment.GetCommandLineArgs())
        {
            if (arg.StartsWith("22_22", StringComparison.Ordinal))
                map = "22_22";
        }

        SessionState.SetString(MapKey, map);
        SetStage(1);
        SetFrames(0);
        EditorSceneManager.OpenScene("Assets/Resources/Scenes/" + map + ".unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static int Stage
    {
        get => SessionState.GetInt(StageKey, 0);
        set => SessionState.SetInt(StageKey, value);
    }

    static int Frames
    {
        get => SessionState.GetInt(FramesKey, 0);
        set => SessionState.SetInt(FramesKey, value);
    }

    static void SetStage(int value) => Stage = value;
    static void SetFrames(int value) => Frames = value;

    static void Poll()
    {
        string map = SessionState.GetString(MapKey, string.Empty);
        if (string.IsNullOrEmpty(map) || EditorApplication.isCompiling)
            return;

        try
        {
            if (Stage == 90 || Stage == 99)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    int exitCode = Stage == 90 ? 0 : 1;
                    SessionState.EraseString(MapKey);
                    EditorApplication.Exit(exitCode);
                }
                return;
            }

            if (!EditorApplication.isPlaying)
                return;

            Frames++;
            L2MapStateController controller = FindController();
            switch (Stage)
            {
                case 1:
                    if (Frames < 45)
                        return;
                    controller.SetSeason(L2MapSeasonRules.Winter);
                    controller.SetAllZoneStates(2);
                    CaptureSeasonActors(controller);
                    SetStage(2);
                    SetFrames(0);
                    break;

                case 2:
                    if (Frames < 45)
                        return;
                    _seasonActiveSlotsBeforeHide = CountActiveSlots(SeasonRenderers);
                    controller.SetSeason(L2MapSeasonRules.Summer);
                    controller.SetAllZoneStates(4);
                    SetStage(3);
                    SetFrames(0);
                    break;

                case 3:
                    if (Frames < 3)
                        return;
                    ValidateHidden(SeasonActors, SeasonGroups, SeasonRenderers, "Summer");
                    controller.SetSeason(L2MapSeasonRules.Winter);
                    controller.SetAllZoneStates(2);
                    SetStage(4);
                    SetFrames(0);
                    break;

                case 4:
                    if (Frames < 45)
                        return;
                    ValidateVisible(SeasonActors, SeasonGroups, "Winter restart");
                    _seasonRestartedGroups = CountSpawnedGroups(SeasonGroups);
                    if (_seasonRestartedGroups == 0)
                        throw new InvalidOperationException("No seasonal particle group spawned after Winter was restored");
                    CaptureZoneActor(controller);
                    ForceGameObjectDraw(ZoneGroups);
                    SetStage(7);
                    SetFrames(0);
                    break;

                case 7:
                    if (Frames < 45)
                        return;
                    _zoneActiveSlotsBeforeHide = CountActiveSlots(ZoneRenderers);
                    _zoneDetachedSlotsBeforeHide = CountDetachedSlots(ZoneRenderers, _zoneActor.transform);
                    if (_zoneActiveSlotsBeforeHide == 0 || _zoneDetachedSlotsBeforeHide == 0)
                        throw new InvalidOperationException("CPU validation did not produce active detached GameObject Renderers");
                    controller.SetZoneState(_zoneRef, _hiddenZoneState);
                    SetStage(5);
                    SetFrames(0);
                    break;

                case 5:
                    if (Frames < 3)
                        return;
                    ValidateHidden(new[] { _zoneActor }, ZoneGroups, ZoneRenderers,
                        "ZoneState=" + _hiddenZoneState);
                    controller.SetZoneState(_zoneRef, _visibleZoneState);
                    SetStage(6);
                    SetFrames(0);
                    break;

                case 6:
                    if (Frames < 45)
                        return;
                    ValidateVisible(new[] { _zoneActor }, ZoneGroups, "ZoneState restart");
                    _zoneRestartedGroups = CountSpawnedGroups(ZoneGroups);
                    if (_zoneRestartedGroups == 0)
                        throw new InvalidOperationException("No zonal particle group spawned after its visible ZoneState was restored");
                    controller.SetSeason(L2MapSeasonRules.Summer);
                    controller.ResetZoneStates();
                    Debug.Log("L2_MAP_STATE_PLAY_CHECK map=" + map
                        + " seasonActors=" + SeasonActors.Count
                        + " seasonActiveSlotsBeforeHide=" + _seasonActiveSlotsBeforeHide
                        + " seasonRestartedGroups=" + _seasonRestartedGroups
                        + " zoneRef=" + _zoneRef
                        + " zoneActiveSlotsBeforeHide=" + _zoneActiveSlotsBeforeHide
                        + " zoneDetachedSlotsBeforeHide=" + _zoneDetachedSlotsBeforeHide
                        + " zoneRestartedGroups=" + _zoneRestartedGroups
                        + " failures=0");
                    SetStage(90);
                    EditorApplication.isPlaying = false;
                    break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SetStage(99);
            if (EditorApplication.isPlaying)
                EditorApplication.isPlaying = false;
        }
    }

    static L2MapStateController FindController()
    {
        L2MapStateController[] controllers = UnityEngine.Object.FindObjectsByType<L2MapStateController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (controllers.Length != 1)
            throw new InvalidOperationException("Expected one map-state controller, found " + controllers.Length);
        return controllers[0];
    }

    static void CaptureSeasonActors(L2MapStateController controller)
    {
        SeasonActors.Clear();
        SeasonGroups.Clear();
        SeasonRenderers.Clear();
        foreach (L2MapStateActor actor in controller.Actors)
        {
            if (actor == null || actor.Kind != L2MapStateActorKind.Effect
                || !actor.gameObject.activeSelf
                || !L2MapSeasonRules.IsVisible(actor.Group, L2MapSeasonRules.Winter)
                || L2MapSeasonRules.IsVisible(actor.Group, L2MapSeasonRules.Summer))
                continue;

            SeasonActors.Add(actor);
            ParticleGroupV2[] groups = actor.GetComponentsInChildren<ParticleGroupV2>(true);
            SeasonGroups.AddRange(groups);
            foreach (ParticleGroupV2 group in groups)
                SeasonRenderers.AddRange(group.GetComponentsInChildren<Renderer>(true));
        }
        if (SeasonActors.Count == 0 || SeasonGroups.Count == 0)
            throw new InvalidOperationException("No Winter-only particle actors were found");
    }

    static void CaptureZoneActor(L2MapStateController controller)
    {
        ZoneGroups.Clear();
        ZoneRenderers.Clear();
        _zoneActor = null;
        foreach (L2MapStateActor actor in controller.Actors)
        {
            if (actor == null || actor.Kind != L2MapStateActorKind.Effect
                || actor.ZoneRef <= 0 || !actor.gameObject.activeSelf
                || CountSpawnedGroups(actor.GetComponentsInChildren<ParticleGroupV2>(true)) == 0)
                continue;

            for (int state = 1; state < 10; state++)
            {
                if (L2MapEventEffect.IsZoneStateVisible(actor.ZoneRenderStates, state))
                    continue;
                _zoneActor = actor;
                _zoneRef = actor.ZoneRef;
                _visibleZoneState = controller.ZoneController is L2ZoneStateController zones
                    ? zones.GetZoneState(actor.ZoneRef) : 0;
                _hiddenZoneState = state;
                break;
            }
            if (_zoneActor != null)
                break;
        }

        if (_zoneActor == null)
            throw new InvalidOperationException("No visible zonal particle actor with a hidden state was found");
        ParticleGroupV2[] groups = _zoneActor.GetComponentsInChildren<ParticleGroupV2>(true);
        ZoneGroups.AddRange(groups);
        foreach (ParticleGroupV2 group in groups)
            ZoneRenderers.AddRange(group.GetComponentsInChildren<Renderer>(true));
        if (ZoneGroups.Count == 0)
            throw new InvalidOperationException(_zoneActor.name + " has no ParticleGroupV2");
    }

    static void ValidateHidden(IEnumerable<L2MapStateActor> actors,
        IEnumerable<ParticleGroupV2> groups, List<Renderer> trackedRenderers, string context)
    {
        foreach (L2MapStateActor actor in actors)
        {
            if (actor.gameObject.activeSelf)
                throw new InvalidOperationException(actor.name + " remained active at " + context);
        }
        foreach (ParticleGroupV2 group in groups)
        {
            if (group.MapStateVisible)
                throw new InvalidOperationException(group.name + " map gate remained visible at " + context);
        }

        int activeSlots = CountActiveSlots(trackedRenderers);
        int enabledRenderers = CountEnabledRenderers(trackedRenderers);
        if (activeSlots != 0 || enabledRenderers != 0)
        {
            throw new InvalidOperationException("Particle slots remained after " + context
                + ": active=" + activeSlots + ", enabled=" + enabledRenderers);
        }
    }

    static void ValidateVisible(IEnumerable<L2MapStateActor> actors,
        IEnumerable<ParticleGroupV2> groups, string context)
    {
        foreach (L2MapStateActor actor in actors)
        {
            if (!actor.gameObject.activeSelf)
                throw new InvalidOperationException(actor.name + " did not reactivate at " + context);
        }
        foreach (ParticleGroupV2 group in groups)
        {
            if (!group.MapStateVisible)
                throw new InvalidOperationException(group.name + " map gate did not reopen at " + context);
        }
    }

    static int CountActiveSlots(IEnumerable<Renderer> renderers)
    {
        int count = 0;
        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.gameObject.activeInHierarchy)
                count++;
        }
        return count;
    }

    static int CountEnabledRenderers(IEnumerable<Renderer> renderers)
    {
        int count = 0;
        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.enabled)
                count++;
        }
        return count;
    }

    static int CountDetachedSlots(IEnumerable<Renderer> renderers, Transform actorRoot)
    {
        int count = 0;
        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.gameObject.activeInHierarchy
                && !renderer.transform.IsChildOf(actorRoot))
                count++;
        }
        return count;
    }

    static void ForceGameObjectDraw(IEnumerable<ParticleGroupV2> groups)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic;
        var gpuField = typeof(ParticleGroupV2).GetField("_useGpuInstancing", flags);
        var coordinateField = typeof(ParticleGroupV2).GetField("_coordinateSystem", flags);
        if (gpuField == null || coordinateField == null)
            throw new InvalidOperationException("ParticleGroupV2 CPU validation fields were not found");
        foreach (ParticleGroupV2 group in groups)
        {
            if (!group.isActiveAndEnabled)
                continue;
            gpuField.SetValue(group, false);
            coordinateField.SetValue(group, L2ParticleCoordinateSystem.Spray);
            L2MapEffectBootstrap.EnsureStarted(group);
        }
    }

    static int CountSpawnedGroups(IEnumerable<ParticleGroupV2> groups)
    {
        int count = 0;
        foreach (ParticleGroupV2 group in groups)
        {
            if (group.EffectiveStreamVisible && group.SpawnedTotal > 0)
                count++;
        }
        return count;
    }
}
#endif
