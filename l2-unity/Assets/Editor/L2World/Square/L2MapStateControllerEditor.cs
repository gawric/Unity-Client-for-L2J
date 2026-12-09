#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(L2MapStateController))]
public sealed class L2MapStateControllerEditor : Editor
{
    static readonly string[] SeasonLabels = {
        "Default (без сезонного фильтра)",
        "Winter (03_Winter)",
        "Spring (04_Spring)",
        "Summer (05_Summer)",
        "Anniversary (02_Anniversary)"
    };

    static readonly string[] CastleLabels = {
        "Neutral (0) — Good и Evil скрыты",
        "Good (1)",
        "Evil (2)"
    };

    int _seasonIndex = -1;
    int _zoneIndex;
    int _stateIndex;
    int _castleEventIndex = -1;
    int _castleStateIndex;

    void OnEnable()
    {
        SyncSeason();
        _castleEventIndex = -1;
    }

    public override void OnInspectorGUI()
    {
        var controller = (L2MapStateController)target;
        EditorGUILayout.LabelField("Карта", controller.MapId);
        EditorGUILayout.LabelField("Актёры", controller.ActorCount.ToString());
        if (controller.ActorCount == 0)
        {
            EditorGUILayout.HelpBox("Пересоберите квадрат: в этой сцене ещё нет L2MapStateActor.", MessageType.Info);
            return;
        }

        int staticMeshes = 0;
        int effects = 0;
        int active = 0;
        foreach (L2MapStateActor actor in controller.Actors)
        {
            if (actor == null)
                continue;
            if (actor.Kind == L2MapStateActorKind.StaticMesh)
                staticMeshes++;
            else
                effects++;
            if (actor.gameObject.activeSelf)
                active++;
        }
        EditorGUILayout.LabelField("StaticMesh / Эффекты / Сейчас активно",
            staticMeshes + " / " + effects + " / " + active);
        EditorGUILayout.Space();

        if (_seasonIndex < 0)
            SyncSeason();
        EditorGUILayout.LabelField("Сезон", EditorStyles.boldLabel);
        int newSeason = EditorGUILayout.Popup("Набор", _seasonIndex, SeasonLabels);
        if (newSeason != _seasonIndex)
        {
            _seasonIndex = newSeason;
            Apply(controller, () => controller.SetSeason(L2MapSeasonRules.Supported[_seasonIndex]));
        }
        EditorGUILayout.Space();

        DrawCastleControls(controller);
        EditorGUILayout.Space();
        DrawZoneControls(controller);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Работает и во время Play. Будущий серверный адаптер должен вызвать "
            + "ApplyServerState для этого же контроллера; отдельной сетевой логики актёрам не нужно.",
            MessageType.None);
    }

    void DrawCastleControls(L2MapStateController controller)
    {
        int[] eventIds = controller.AvailableCastleEventIds();
        EditorGUILayout.LabelField("CastleGood / CastleEvil", EditorStyles.boldLabel);
        if (eventIds.Length == 0)
        {
            EditorGUILayout.HelpBox("В карте нет эффектов с Good/Evil-привязками.", MessageType.Info);
            return;
        }

        if (_castleEventIndex < 0)
        {
            _castleEventIndex = 0;
            _castleStateIndex = (int)controller.GetCastleState(eventIds[0]);
        }
        _castleEventIndex = Mathf.Clamp(_castleEventIndex, 0, eventIds.Length - 1);
        var eventLabels = new string[eventIds.Length];
        for (int i = 0; i < eventIds.Length; i++)
            eventLabels[i] = "EventId = " + eventIds[i];

        int newEventIndex = EditorGUILayout.Popup("Событие", _castleEventIndex, eventLabels);
        if (newEventIndex != _castleEventIndex)
        {
            _castleEventIndex = newEventIndex;
            _castleStateIndex = (int)controller.GetCastleState(eventIds[_castleEventIndex]);
        }

        int eventId = eventIds[_castleEventIndex];
        int newState = EditorGUILayout.Popup("Состояние", _castleStateIndex, CastleLabels);
        if (newState != _castleStateIndex)
        {
            _castleStateIndex = newState;
            var state = (L2CastleEventState)newState;
            Apply(controller, () => controller.SetCastleState(eventId, state));
        }
        if (GUILayout.Button("Вернуть все Castle-события в Neutral"))
        {
            Apply(controller, controller.ResetCastleStates);
            _castleStateIndex = (int)L2CastleEventState.Neutral;
        }
    }

    void DrawZoneControls(L2MapStateController controller)
    {
        int[] zoneRefs = controller.AvailableZoneRefs();
        EditorGUILayout.LabelField("ZoneRenderState", EditorStyles.boldLabel);
        if (zoneRefs.Length == 0)
        {
            EditorGUILayout.HelpBox("В карте нет актёров с ZoneRenderState и ZoneRef.", MessageType.Info);
            return;
        }
        _zoneIndex = Mathf.Clamp(_zoneIndex, 0, zoneRefs.Length - 1);
        var zoneLabels = new string[zoneRefs.Length];
        for (int i = 0; i < zoneRefs.Length; i++)
            zoneLabels[i] = "ZoneInfo ref=" + zoneRefs[i];
        _zoneIndex = EditorGUILayout.Popup("Зона", _zoneIndex, zoneLabels);
        _stateIndex = EditorGUILayout.IntSlider("Индекс состояния", _stateIndex, 0, 9);
        EditorGUILayout.LabelField("0 — нейтральное состояние; маска актёра использует бит 1 << индекс.", GUILayout.Width(360));

        if (GUILayout.Button("Применить только выбранной ZoneInfo"))
        {
            int zoneRef = zoneRefs[_zoneIndex];
            int state = _stateIndex;
            Apply(controller, () => controller.SetZoneState(zoneRef, state));
        }
        if (GUILayout.Button("Применить индекс всем зонам карты"))
        {
            int state = _stateIndex;
            Apply(controller, () => controller.SetAllZoneStates(state));
        }
        if (GUILayout.Button("Вернуть все зоны в состояние 0"))
            Apply(controller, controller.ResetZoneStates);
    }

    void SyncSeason()
    {
        var controller = (L2MapStateController)target;
        _seasonIndex = Array.IndexOf(L2MapSeasonRules.Supported, controller.SelectedSeason);
        if (_seasonIndex < 0)
            _seasonIndex = 0;
    }

    static void Apply(L2MapStateController controller, Action action)
    {
        action();
        EditorUtility.SetDirty(controller);
        foreach (Component component in controller.GetComponents<Component>())
            EditorUtility.SetDirty(component);
        if (!Application.isPlaying)
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        SceneView.RepaintAll();
        EditorApplication.RepaintHierarchyWindow();
    }
}
#endif
