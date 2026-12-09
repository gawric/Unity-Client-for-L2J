using System;
using UnityEngine;

/// <summary>
/// Applies the original UParticleEmitter.WeatherRangeTime windows to one map emitter part.
/// Authored values stay in HHMM; WorldClock supplies fractional hours in [0, 24).
/// </summary>
[DisallowMultipleComponent]
public sealed class L2MapEffectTimeWindow : MonoBehaviour
{
    public const float FadePerHour = 250f;
    static readonly int OpacityRatioId = Shader.PropertyToID("_OpacityRatio");

    [Serializable]
    public struct Window
    {
        public float Min;
        public float Max;
    }

    [SerializeField] Window[] _windows = Array.Empty<Window>();

    ParticleGroupV2 _group;
    Renderer[] _renderers;
    MaterialPropertyBlock _rendererProperties;
    float _appliedRatio = -1f;

    public int WindowCount => _windows != null ? _windows.Length : 0;
    public float CurrentRatio => _appliedRatio;

    public void Configure(Window[] windows)
    {
        _windows = windows != null ? (Window[])windows.Clone() : Array.Empty<Window>();
        _appliedRatio = -1f;
    }

    /// <summary>Exact High Elf conversion used by UParticleEmitter::Serialize.</summary>
    public static float AuthoredHours(float hhmm)
    {
        int hour = (int)(hhmm / 100f);
        float rest = hhmm - hour * 100;
        float fraction = rest - (int)rest;
        return hour + (int)rest * (1f / 60f)
            + (int)(fraction * 100f / 60f) * (1f / 3600f);
    }

    /// <summary>Strict Min &lt; hour &lt; Max, with the original 250-per-hour edge fade.</summary>
    public static float RatioAt(Window[] windows, float worldHours)
    {
        if (windows == null || windows.Length == 0)
            return 1f;

        float best = 0f;
        for (int i = 0; i < windows.Length; i++)
        {
            float min = AuthoredHours(windows[i].Min);
            float max = AuthoredHours(windows[i].Max);
            if (min < worldHours && worldHours < max)
            {
                float edge = Mathf.Min(worldHours - min, max - worldHours);
                best = Mathf.Max(best, Mathf.Min(1f, edge * FadePerHour));
            }
        }
        return best;
    }

    void OnEnable()
    {
        _group = GetComponent<ParticleGroupV2>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        WorldClock clock = WorldClock.Instance;
        Apply(clock != null ? clock.WorldHours : 17f);
    }

    void Update()
    {
        WorldClock clock = WorldClock.Instance;
        if (clock == null)
            clock = FindFirstObjectByType<WorldClock>(FindObjectsInactive.Include);
        Apply(clock != null ? clock.WorldHours : 17f);
    }

    /// <summary>Public for deterministic editor validation at any point of the 24-hour cycle.</summary>
    public void Apply(float worldHours)
    {
        if (_group == null)
            _group = GetComponent<ParticleGroupV2>();

        float ratio = RatioAt(_windows, worldHours);
        if (_appliedRatio >= 0f && Mathf.Abs(ratio - _appliedRatio) < 0.00001f)
            return;

        _appliedRatio = ratio;
        if (_group != null)
        {
            _group.SetStreamVisible(ratio > 0f);
            _group.SetRuntimeMaterialFloat(OpacityRatioId, ratio);
            return;
        }

        // Advanced DeFire replaces a one-particle sprite with a persistent two-pass
        // renderer. Disable only its renderers: this component must keep receiving
        // Update so the flame can turn on again when its night window begins.
        if (_renderers == null)
            _renderers = GetComponentsInChildren<Renderer>(true);
        if (_rendererProperties == null)
            _rendererProperties = new MaterialPropertyBlock();
        foreach (Renderer renderer in _renderers)
        {
            if (renderer == null)
                continue;
            renderer.enabled = ratio > 0f;
            renderer.GetPropertyBlock(_rendererProperties);
            _rendererProperties.SetFloat(OpacityRatioId, ratio);
            renderer.SetPropertyBlock(_rendererProperties);
        }
    }
}
