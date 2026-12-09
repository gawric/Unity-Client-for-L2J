#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Deterministic validation of data-driven event and zone visibility rules.</summary>
public static class L2MapEventEffectValidation
{
    [MenuItem("Tools/L2 World/Effects/Validate L2GameEvent rules")]
    public static void ValidateOpenScene()
    {
        Validate(null);
    }

    /// <summary>CLI: -executeMethod L2MapEventEffectValidation.RunFromArgs -l2Map 22_22</summary>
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

        L2MapEventEffect[] effects = UnityEngine.Object.FindObjectsByType<L2MapEventEffect>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (effects.Length == 0)
            throw new InvalidOperationException((map ?? "Open scene") + " has no L2MapEventEffect components");

        int good = 0;
        int evil = 0;
        int show = 0;
        foreach (L2MapEventEffect effect in effects)
        {
            foreach (L2MapEventEffect.Binding binding in effect.Bindings)
            {
                if (binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow)
                    good++;
                else if (binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow)
                    evil++;
                else if (binding.EventCmd == L2MapEventEffect.Show)
                    show++;
            }
        }

        L2MapEventEffect.ResetEventStates();
        CheckCastleStates(effects, 0);
        CheckCastleStates(effects, 1);
        CheckCastleStates(effects, 2);
        CheckCastleStates(effects, 0);

        foreach (L2MapEventEffect effect in effects)
        {
            // Zone gating is checked independently below; do not mistake its veto for an event failure.
            if (effect.ZoneRenderStates.Length != 0)
                continue;
            foreach (L2MapEventEffect.Binding binding in effect.Bindings)
            {
                if (binding.EventCmd != L2MapEventEffect.Show)
                    continue;
                L2MapEventEffect.SetEventState(binding.EventId, false);
                if (effect.IsVisible)
                    throw new InvalidOperationException(effect.name + " ignored LEC_Show(false)");
                L2MapEventEffect.SetEventState(binding.EventId, true);
                if (!effect.IsVisible)
                    throw new InvalidOperationException(effect.name + " ignored LEC_Show(true)");
            }
        }

        L2MapEventEffect.ResetEventStates();
        CheckZoneStates(effects, map);
        L2MapEventEffect.ResetEventStates();
        Debug.Log("L2_GAME_EVENT_CHECK map=" + (map ?? "open")
            + " actors=" + effects.Length + " goodBindings=" + good + " evilBindings=" + evil
            + " showBindings=" + show + " states=0,1,2,0 failures=0");
    }

    static void CheckCastleStates(L2MapEventEffect[] effects, int state)
    {
        var ids = new System.Collections.Generic.HashSet<int>();
        foreach (L2MapEventEffect effect in effects)
        {
            foreach (L2MapEventEffect.Binding binding in effect.Bindings)
            {
                if (binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow
                    || binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow)
                    ids.Add(binding.EventId);
            }
        }
        foreach (int id in ids)
            L2MapEventEffect.SetCastleEventState(id, state);

        foreach (L2MapEventEffect effect in effects)
        {
            if (effect.ZoneRenderStates.Length != 0)
                continue;
            L2MapEventEffect.Binding[] bindings = effect.Bindings;
            if (bindings.Length != 1)
                continue;
            L2MapEventEffect.Binding binding = bindings[0];
            bool expected = binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow ? state == 1
                : binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow ? state == 2
                : effect.IsVisible;
            if (binding.EventCmd != L2MapEventEffect.CastleGoodEffectShow
                && binding.EventCmd != L2MapEventEffect.CastleEvilEffectShow)
                continue;
            CheckVisibility(effect, expected, "castle state " + state);
        }
    }

    static void CheckZoneStates(L2MapEventEffect[] effects, string map)
    {
        int actors = 0;
        int neutralHidden = 0;
        int transitions = 0;
        int eventBoundActors = 0;
        foreach (L2MapEventEffect effect in effects)
        {
            int[] states = effect.ZoneRenderStates;
            if (states.Length == 0)
                continue;
            actors++;
            if (effect.Bindings.Length != 0)
                eventBoundActors++;

            int allowedMask = 0;
            foreach (int state in states)
            {
                if (state >= 1 && state <= 10)
                    allowedMask |= 1 << (state - 1);
            }
            bool defaultEventsVisible = DefaultEventsVisible(effect.Bindings);

            for (int stateIndex = 0; stateIndex < 10; stateIndex++)
            {
                effect.SetZoneRenderState(stateIndex);
                bool zoneAllowed = allowedMask == 0 || (allowedMask & (1 << stateIndex)) != 0;
                CheckVisibility(effect, zoneAllowed && defaultEventsVisible,
                    "zone state index " + stateIndex);
                transitions++;
            }

            effect.SetZoneRenderState(0);
            if ((allowedMask & 1) == 0 && allowedMask != 0)
                neutralHidden++;
        }
        Debug.Log("L2_ZONE_STATE_CHECK map=" + (map ?? "open") + " actors=" + actors
            + " neutralHidden=" + neutralHidden + " transitions=" + transitions
            + " eventBoundActors=" + eventBoundActors + " failures=0");
    }

    static bool DefaultEventsVisible(L2MapEventEffect.Binding[] bindings)
    {
        foreach (L2MapEventEffect.Binding binding in bindings)
        {
            // ResetEventStates leaves LEC_Show enabled and both castle variants disabled.
            if (binding.EventCmd == L2MapEventEffect.CastleGoodEffectShow
                || binding.EventCmd == L2MapEventEffect.CastleEvilEffectShow)
                return false;
        }
        return true;
    }

    static void CheckVisibility(L2MapEventEffect effect, bool expected, string context)
    {
        if (effect.IsVisible != expected)
            throw new InvalidOperationException(effect.name + " wrong visibility at " + context);
        foreach (Transform child in effect.transform)
        {
            if (child.gameObject.activeSelf != expected)
                throw new InvalidOperationException(effect.name + "/" + child.name
                    + " active state differs at " + context);
        }
    }
}
#endif
