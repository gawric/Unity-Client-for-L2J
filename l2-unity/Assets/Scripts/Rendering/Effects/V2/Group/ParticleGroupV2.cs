using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Thin V2 emitter: authored fields + stream + slot set + draw batch.
/// ParticleGroup vs ParticleSingle is flags (maxCount, respawn, stretch), not a second class.
/// No loop/hold, JobPump, or home-flight. Legacy ParticleGroup stays on old prefabs.
/// </summary>
public sealed class ParticleGroupV2 : EffectPart, IParticleEmitterV2
{
    [SerializeField] L2Particle _owner;
    [SerializeField] Renderer[] _particles;
    [Header("Spawning (UC)")]
    [SerializeField] float _startDelay;
    [SerializeField] int _countPerSecond = 15;
    [HideInInspector] [SerializeField] bool _automaticInitialSpawning;
    [HideInInspector] [SerializeField] float _automaticLifetimeCenter = 1f;
    [SerializeField] int _maxCount = 1;
    [HideInInspector] [SerializeField] bool _cloneParticlesToMaxCount;
    [HideInInspector] [SerializeField] int _cloneParticleLimit = 64;
    [HideInInspector] [SerializeField] bool _useGpuInstancing = true;
    [HideInInspector] [SerializeField] L2ParticleCoordinateSystem _coordinateSystem;
    [SerializeField] bool _isBurstSpawning;
    [HideInInspector] [SerializeField] float _relativeWarmupTime;
    [HideInInspector] [SerializeField] float _warmupTicksPerSecond;
    [Header("Timing (UC)")]
    [SerializeField] float _duration = 0.2f;
    [SerializeField] bool _hasFixedDuration = true;
    [HideInInspector] [SerializeField] bool _instantKillAtCastEnd;
    [Tooltip("UC RespawnDeadParticles. Independent of HasFixedDuration.")]
    [SerializeField] bool _respawnDeadParticles = true;
    [HideInInspector]
    [Tooltip("Persistent map emitter: prefill automatic particles with evenly staggered ages.")]
    [SerializeField] bool _steadyStart;
    [HideInInspector]
    [Tooltip("UC MaxParticles=1 + no respawn: AdjustparticleLife stretches shader life to HitTime.")]
    [SerializeField] bool _stretchParticleLifeToWindow;
    [Tooltip("NSkillProjectile / NPC deco: keep emitting until the host GO is destroyed.")]
    [SerializeField] bool _hostOwnedEmission;
    [Tooltip("Write HE-style EffectLog snapshot to Logs/ParticleGroupV2Compare.txt")]
    [SerializeField] bool _compareLogEnabled;

    ParticleSlotSet _slots;
    ParticleDrawBatch _batch;
    ParticleStreamRuntime _runtime;
    ParticleLifetimePolicy _lifetimePolicy = ParticleLifetimePolicy.Authored;
    float _emissionWindow = 1f;
    bool _hasExternalEmissionWindow;
    bool _streamVisible = true;
    bool _mapStateVisible = true;
    bool _destroying;
    bool _forceAuthoredTiming;
    Material[] _runtimeMaterialInstances;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    bool _loggedHiddenTick;
#endif
    bool _windFlightTrace;
    string _windCaster;
    float _windPlayAt;
    int _windTraceStage;

    public bool CompareLogEnabled => _compareLogEnabled;
    public bool IsGpuDraw => _runtime != null && _runtime.IsGpuDraw;
    public Material[] GpuMaterials => _runtime != null ? _runtime.GpuMaterials : null;
    public bool IsComplete => _runtime != null && _runtime.IsComplete;
    public int SpawnedTotal => _runtime != null ? _runtime.SpawnedTotal : 0;
    public ParticleLifetimePolicy LifetimePolicy => _lifetimePolicy;
    public bool MapStateVisible => _mapStateVisible;
    public bool EffectiveStreamVisible => _streamVisible && _mapStateVisible;

    public bool TryGetActiveParticleSpawnTime(int spawnCounter, out float particleSpawnTime)
    {
        particleSpawnTime = 0f;
        return _runtime != null &&
               _runtime.TryGetActiveParticleSpawnTime(spawnCounter, out particleSpawnTime);
    }

    /// <summary>
    /// How long this emitter's particles are authored to stay up.
    /// Looping and host-owned streams keep the composite clock.
    /// </summary>
    public float AuthoredHoldSeconds()
    {
        if (_respawnDeadParticles || _hostOwnedEmission)
        {
            return 0f;
        }

        return _duration > 0f ? _duration : 0f;
    }

    public static float LongestAuthoredHold(Component root)
    {
        if (root == null)
        {
            return 0f;
        }

        float longest = 0f;
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
            {
                longest = Mathf.Max(longest, groups[i].AuthoredHoldSeconds());
            }
        }

        return longest;
    }
    public bool HasFixedDuration => _hasFixedDuration;
    public float AuthoredDuration => Mathf.Max(0.01f, _duration);
    public ParticleDrawBatch DrawBatch
    {
        get
        {
            EnsureRuntime();
            return _batch;
        }
    }

    public ParticleGroupAuthoring CaptureAuthoring()
    {
        return new ParticleGroupAuthoring
        {
            particles = _particles,
            startDelay = _startDelay,
            // UParticleEmitter::UpdateParticles: automatic spawning owns the rate
            // even when InitialParticlesPerSecond is also serialized.
            countPerSecond = _automaticInitialSpawning
                ? Mathf.Max(1, _maxCount) / Mathf.Max(0.01f, _automaticLifetimeCenter)
                : _countPerSecond,
            maxCount = _maxCount,
            cloneToMaxCount = _cloneParticlesToMaxCount,
            cloneLimit = _cloneParticleLimit,
            useGpuInstancing = _useGpuInstancing,
            coordinateSystem = _coordinateSystem,
            isBurstSpawning = _isBurstSpawning,
            relativeWarmupTime = _relativeWarmupTime,
            warmupTicksPerSecond = _warmupTicksPerSecond,
            duration = _duration,
            hasFixedDuration = _hasFixedDuration || _forceAuthoredTiming,
            instantKillAtCastEnd = _instantKillAtCastEnd,
            // Cast-window: UC RespawnDeadParticles (serialized). Fixed-duration
            // parts keep the old no-respawn rule so existing projectile prefabs
            // without this field do not start looping.
            respawnDeadParticles =
                _hostOwnedEmission ||
                (!_forceAuthoredTiming && !_hasFixedDuration && _respawnDeadParticles),
            steadyStart = _steadyStart,
            hostOwnedEmission = _hostOwnedEmission,
            stretchParticleLifeToWindow =
                !_forceAuthoredTiming && _stretchParticleLifeToWindow
        };
    }

    /// <summary>
    /// NPC deco / NSkillProjectile: keep emitting until StopPart. Call before PlayPart.
    /// </summary>
    public void BindHostOwnedEmission()
    {
        _hostOwnedEmission = true;
    }

    /// <summary>
    /// Native transient actors play each emitter with the UC duration/lifetime.
    /// They do not stretch MaxParticles=1 streams to the skill cast window.
    /// Call before Setup/PlayPart.
    /// </summary>
    public void BindAuthoredTiming()
    {
        _forceAuthoredTiming = true;
        _hasExternalEmissionWindow = false;
        _lifetimePolicy = ParticleLifetimePolicy.Authored;
        _emissionWindow = Mathf.Max(0.01f, _duration);
    }

    public void SetStreamVisible(bool visible)
    {
        _streamVisible = visible;
        _runtime?.SetVisible(EffectiveStreamVisible);
    }

    /// <summary>
    /// Map season/zone visibility also owns detached world-space particle slots.
    /// Kill them before the actor hierarchy is disabled; the next map-state activation
    /// starts a fresh stream through L2MapEffectBootstrap.
    /// </summary>
    public void SetMapStateVisible(bool visible)
    {
        _mapStateVisible = visible;
        _runtime?.SetVisible(EffectiveStreamVisible);
        if (!visible)
        {
            _runtime?.Stop(EmitterStopMode.Kill);
        }
    }

    public override void Setup(EffectSettings settings, MagicCastData castData)
    {
        _settings = settings;
        _castData = castData;
        ResolveEmissionWindow(settings, castData);
        EnsureRuntime().Bind(CaptureAuthoring());
    }

    /// <summary>
    /// Reads a material property before an optional instance-local override.
    /// </summary>
    public bool TryGetMaterialVector(int propertyId, out Vector4 value)
    {
        Material material = ResolveSlotMaterial();
        if (material == null || !material.HasProperty(propertyId))
        {
            value = Vector4.zero;
            return false;
        }

        value = material.GetVector(propertyId);
        return true;
    }

    /// <summary>
    /// Writes a material property on this spawned emitter instance without
    /// changing the prefab material asset.
    /// </summary>
    public void SetRuntimeMaterialVector(int propertyId, Vector4 value)
    {
        EnsureRuntimeMaterialInstances();
        WriteMaterialVector(_runtimeMaterialInstances, propertyId, value);
        Material[] gpu = GpuMaterials;
        if (gpu != null && gpu != _runtimeMaterialInstances)
        {
            WriteMaterialVector(gpu, propertyId, value);
        }
    }

    /// <summary>Writes a float on CPU and GPU materials without changing the source asset.</summary>
    public void SetRuntimeMaterialFloat(int propertyId, float value)
    {
        EnsureRuntimeMaterialInstances();
        WriteMaterialFloat(_runtimeMaterialInstances, propertyId, value);
        Material[] gpu = GpuMaterials;
        if (gpu != null && gpu != _runtimeMaterialInstances)
        {
            WriteMaterialFloat(gpu, propertyId, value);
        }
    }

    static void WriteMaterialFloat(Material[] materials, int propertyId, float value)
    {
        if (materials == null)
        {
            return;
        }

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material != null && material.HasProperty(propertyId))
            {
                material.SetFloat(propertyId, value);
            }
        }
    }

    /// <summary>
    /// Composite policy (ShotProjectile / Stationary) pushes the window.
    /// Group does not interpret HitTime vs FlightTime.
    /// </summary>
    public void SetEmissionWindow(float windowSeconds, EmitterStopMode stopMode)
    {
        _hasExternalEmissionWindow = true;
        _emissionWindow = Mathf.Max(0.01f, windowSeconds);
        _instantKillAtCastEnd = stopMode == EmitterStopMode.Kill;
        _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
    }

    public override void PlayPart()
    {
        if (!isActiveAndEnabled)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Debug.LogWarning(
                // "[ParticleGroupV2] Play SKIP inactive '" + name +
                // "' path=" + GetHierarchyPath() +
                // " goActive=" + gameObject.activeInHierarchy +
                // " enabled=" + enabled);
#endif
            return;
        }

        ParticleStreamRuntime runtime = EnsureRuntime();
        ParticleGroupAuthoring authoring = CaptureAuthoring();
        float authoredLife = L2FxAdjustParticleLife.ReadAuthoredMaxLife(
            ResolveSlotRenderer(),
            _duration);
        float particleLife = authoredLife;
        if (authoring.stretchParticleLifeToWindow &&
            _emissionWindow > authoredLife + 1e-4f)
        {
            particleLife = _emissionWindow;
            _lifetimePolicy = ParticleLifetimePolicy.StretchParticleLifetimeToCast;
        }

        authoring.authoredParticleLife = authoredLife;
        authoring.targetParticleLife = particleLife;
        runtime.Bind(authoring);
        runtime.DebugName = name;
        runtime.SetVisible(EffectiveStreamVisible);
        float now = Now();
        float emitWindow = _hostOwnedEmission
            ? float.PositiveInfinity
            : Mathf.Max(_emissionWindow, particleLife);
        runtime.Start(now, emitWindow, particleLife);
        if (WindOrbTrace.Matches(this))
        {
            _windFlightTrace = true;
            _windCaster = WindOrbTrace.Caster(this);
            _windPlayAt = Time.time;
            _windTraceStage = 0;
            Debug.Log(
                "[WINDORB] play caster=" + _windCaster +
                " emitter=" + name +
                " warmup=" + _relativeWarmupTime.ToString("0.###") +
                " authored=" + authoredLife.ToString("0.###") +
                " particleLife=" + particleLife.ToString("0.###") +
                " window=" + _emissionWindow.ToString("0.###") +
                " emitWindow=" + (float.IsInfinity(emitWindow) ? "inf" : emitWindow.ToString("0.###")) +
                " respawn=" + authoring.respawnDeadParticles +
                " max=" + _maxCount +
                " cps=" + _countPerSecond.ToString("0.###") +
                " gpu=" + runtime.IsGpuDraw +
                " slots=" + runtime.SlotCount +
                " visible=" + _streamVisible +
                " hostOwned=" + _hostOwnedEmission);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _loggedHiddenTick = false;
        int slotCount = runtime.SlotCount;
        float warmupFrac = Mathf.Max(0f, _relativeWarmupTime);
        // Debug.Log(
            // "[ParticleGroupV2] Play START '" + name +
            // "' path=" + GetHierarchyPath() +
            // " visible=" + _streamVisible +
            // " gpu=" + runtime.IsGpuDraw +
            // " slots=" + slotCount +
            // " cps=" + _countPerSecond +
            // " max=" + _maxCount +
            // " burst=" + _isBurstSpawning +
            // " hasFixedDuration=" + _hasFixedDuration +
            // " externalWindow=" + _hasExternalEmissionWindow +
            // " instantKill=" + _instantKillAtCastEnd +
            // " window=" + _emissionWindow.ToString("0.###") +
            // " duration=" + _duration.ToString("0.###") +
            // " shaderLife=" + particleLife.ToString("0.###") +
            // " authoredLife=" + authoredLife.ToString("0.###") +
            // " stretch=" + authoring.stretchParticleLifeToWindow +
            // " respawn=" + authoring.respawnDeadParticles +
            // " warmupFrac=" + warmupFrac.ToString("0.###") +
            // " warmupTicks=" + _warmupTicksPerSecond.ToString("0.###") +
            // " now=" + now.ToString("0.###"));
        if (_compareLogEnabled)
        {
            // ParticleGroupV2CompareLog.WritePlay(
                // this,
                // authoring,
                // runtime.GpuMaterials != null && runtime.GpuMaterials.Length > 0
                    // ? runtime.GpuMaterials[0]
                    // : ResolveSlotRenderer() != null
                        // ? ResolveSlotRenderer().sharedMaterial
                        // : null);
        }

        // if (NpcDeco2911Trace.Matches(name))
        {
            // NpcDeco2911Trace.Log(
                // "PlayPart hostOwned=" + _hostOwnedEmission +
                // " streamVisible=" + _streamVisible +
                // " gpuAfterStart=" + runtime.IsGpuDraw +
                // " spawnedTotal=" + runtime.SpawnedTotal);
            // NpcDeco2911Trace.DumpGroup(this);
        }
#endif
    }

    public override void StopPart()
    {
        if (_runtime == null)
        {
            return;
        }

        _runtime.Stop(_runtime.InstantKillAtCastEnd ? EmitterStopMode.Kill : EmitterStopMode.Drain);
    }

    void Update()
    {
        if (!EffectiveStreamVisible)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!_loggedHiddenTick && _runtime != null)
            {
                _loggedHiddenTick = true;
                // Debug.LogWarning(
                    // "[ParticleGroupV2] Tick SKIP hidden '" + name +
                    // "' — streamVisible=false, particles will not spawn/draw.");
            }
#endif
            TraceWindOrb();
            return;
        }

        _runtime?.Tick(Now());
        TraceWindOrb();
    }

    void TraceWindOrb()
    {
        if (!_windFlightTrace || _runtime == null || _windTraceStage >= 2)
        {
            return;
        }

        float age = Time.time - _windPlayAt;
        if (_windTraceStage == 0)
        {
            _windTraceStage = 1;
        }
        else if (age < 0.2f)
        {
            return;
        }
        else
        {
            _windTraceStage = 2;
        }

        Debug.Log(
            "[WINDORB] t=" + age.ToString("0.###") +
            " caster=" + _windCaster +
            " emitter=" + name +
            " active=" + _runtime.CountActive() +
            " spawned=" + _runtime.SpawnedTotal +
            " parent=" + (transform.parent != null ? transform.parent.name : "none"));
    }

    void LateUpdate()
    {
        if (!EffectiveStreamVisible)
        {
            return;
        }

        _runtime?.LateDraw();
    }

    void OnDisable()
    {
        if (_runtime == null)
        {
            return;
        }

        _runtime.Stop(_destroying ? EmitterStopMode.Kill : EmitterStopMode.Drain);
    }

    void OnDestroy()
    {
        _destroying = true;
        _runtime?.Stop(EmitterStopMode.Kill);
        _runtime?.Dispose();
        _runtime = null;
        _batch?.Release();
        _batch = null;
        _slots = null;
        DestroyRuntimeMaterialInstances();
    }

    ParticleStreamRuntime EnsureRuntime()
    {
        if (_runtime != null)
        {
            return _runtime;
        }

        _slots ??= new ParticleSlotSet(this);
        _batch ??= new ParticleDrawBatch();
        _runtime = new ParticleStreamRuntime(this, _slots, _batch);
        return _runtime;
    }

    Renderer ResolveSlotRenderer()
    {
        if (_particles != null)
        {
            for (int i = 0; i < _particles.Length; i++)
            {
                if (_particles[i] != null)
                {
                    return _particles[i];
                }
            }
        }

        return GetComponentInChildren<Renderer>(true);
    }

    Material ResolveSlotMaterial()
    {
        if (_runtimeMaterialInstances != null)
        {
            for (int i = 0; i < _runtimeMaterialInstances.Length; i++)
            {
                if (_runtimeMaterialInstances[i] != null)
                {
                    return _runtimeMaterialInstances[i];
                }
            }
        }

        Renderer renderer = ResolveSlotRenderer();
        return renderer != null ? renderer.sharedMaterial : null;
    }

    void EnsureRuntimeMaterialInstances()
    {
        if (_runtimeMaterialInstances != null)
        {
            return;
        }

        Renderer[] renderers = ResolveSlotRenderers();
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        var cloneBySource = new Dictionary<Material, Material>();
        var clones = new List<Material>();
        for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
        {
            Renderer renderer = renderers[rendererIndex];
            if (renderer == null)
            {
                continue;
            }

            Material[] shared = renderer.sharedMaterials;
            Material[] instanceMaterials = new Material[shared.Length];
            for (int materialIndex = 0; materialIndex < shared.Length; materialIndex++)
            {
                Material source = shared[materialIndex];
                if (source == null)
                {
                    continue;
                }

                if (!cloneBySource.TryGetValue(source, out Material clone))
                {
                    clone = new Material(source)
                    {
                        name = source.name + " (runtime override)"
                    };
                    cloneBySource.Add(source, clone);
                    clones.Add(clone);
                }

                instanceMaterials[materialIndex] = clone;
            }

            renderer.sharedMaterials = instanceMaterials;
        }

        _runtimeMaterialInstances = clones.ToArray();
    }

    Renderer[] ResolveSlotRenderers()
    {
        if (_particles != null && _particles.Length > 0)
        {
            return _particles;
        }

        return GetComponentsInChildren<Renderer>(true);
    }

    static void WriteMaterialVector(Material[] materials, int propertyId, Vector4 value)
    {
        if (materials == null)
        {
            return;
        }

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];
            if (material != null && material.HasProperty(propertyId))
            {
                material.SetVector(propertyId, value);
            }
        }
    }

    void DestroyRuntimeMaterialInstances()
    {
        if (_runtimeMaterialInstances == null)
        {
            return;
        }

        for (int i = 0; i < _runtimeMaterialInstances.Length; i++)
        {
            if (_runtimeMaterialInstances[i] != null)
            {
                Destroy(_runtimeMaterialInstances[i]);
            }
        }

        _runtimeMaterialInstances = null;
    }

    void ResolveEmissionWindow(EffectSettings settings, MagicCastData castData)
    {
        if (_forceAuthoredTiming || _hostOwnedEmission)
        {
            _lifetimePolicy = ParticleLifetimePolicy.Authored;
            _emissionWindow = Mathf.Max(0.01f, _duration);
            return;
        }

        if (_hasExternalEmissionWindow)
        {
            _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
            _emissionWindow = Mathf.Max(0.01f, _emissionWindow);
            return;
        }

        if (_hasFixedDuration)
        {
            _lifetimePolicy = ParticleLifetimePolicy.Authored;
            _emissionWindow = Mathf.Max(0.01f, _duration);
            return;
        }

        _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
        float fallback = Mathf.Max(0.01f, _duration);
        _emissionWindow = EffectCastDurationResolver.Resolve(
            fallback,
            false,
            settings,
            castData,
            out _,
            out _);
        if (_emissionWindow < 0.01f)
        {
            _emissionWindow = fallback;
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    string GetHierarchyPath()
    {
        Transform current = transform;
        string path = current.name;
        while (current.parent != null)
        {
            current = current.parent;
            path = current.name + "/" + path;
        }

        return path;
    }
#endif
}

static class WindOrbTrace
{
    public static bool Matches(Component component)
    {
        Transform current = component != null ? component.transform : null;
        while (current != null)
        {
            if (current.name.IndexOf("el_wind_strike_fl", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    public static string Caster(Component component)
    {
        Transform current = component != null ? component.transform : null;
        while (current != null)
        {
            Entity entity = current.GetComponent<Entity>();
            if (entity != null)
            {
                return entity.name;
            }

            current = current.parent;
        }

        return "detached";
    }
}
