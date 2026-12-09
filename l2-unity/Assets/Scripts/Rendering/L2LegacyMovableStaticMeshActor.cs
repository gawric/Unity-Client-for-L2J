using System;
using UnityEngine;

/// <summary>Serialized Engine.MovableStaticMeshActor L2Movement properties.</summary>
[Serializable]
public sealed class L2LegacyMovableStaticMeshData {
    public int seed;
    public int physics;
    public bool initialized;
    public bool randomStart;
    public bool randomMax;
    public int[] originRotation;
    public int[] rotation;
    public float[] cycleDeltaTime;
    public float[] currentCycleTime;
    public float[] currentMax;
    public float[] accelRatio;
    public int[] rotationRate;
    public int[] rotationMax;
}

/// <summary>
/// Native AMovableStaticMeshActor::physL2Movement rotation-only sway.
/// Array order is Unreal Pitch/Yaw/Roll; native evaluation order is Pitch/Roll/Yaw.
/// </summary>
public sealed class L2LegacyMovableStaticMeshActor : MonoBehaviour {
    static readonly int[] EvaluationOrder = { 0, 2, 1 };

    [SerializeField] L2LegacyMovableStaticMeshData _data;
    [SerializeField] int _sourceRef;
    [SerializeField] string _sourceGroup;
    [SerializeField] float[] _unrealLocation;

    System.Random _random;
    int[] _originRotation;
    int[] _rotation;
    float[] _cycleDeltaTime;
    float[] _currentCycleTime;
    float[] _currentMax;
    bool _initialized;

    public L2LegacyMovableStaticMeshData Data => _data;
    public int SourceRef => _sourceRef;
    public string SourceGroup => _sourceGroup;
    public float[] UnrealLocation => _unrealLocation;

    public void Configure(L2LegacyMovableStaticMeshData data,
            int sourceRef, string sourceGroup, float[] unrealLocation) {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _sourceRef = sourceRef;
        _sourceGroup = sourceGroup ?? string.Empty;
        _unrealLocation = unrealLocation == null ? new float[3] : (float[])unrealLocation.Clone();
    }

    void Awake() {
        if (_data == null) {
            enabled = false;
            return;
        }
        _random = new System.Random(_data.seed);
        _originRotation = (int[])_data.originRotation.Clone();
        _rotation = (int[])_data.rotation.Clone();
        _cycleDeltaTime = (float[])_data.cycleDeltaTime.Clone();
        _currentCycleTime = (float[])_data.currentCycleTime.Clone();
        _currentMax = (float[])_data.currentMax.Clone();
        _initialized = _data.initialized;
        ApplyPose();
    }

    void Update() {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) {
            return;
        }
        if (!_initialized) {
            for (int i = 0; i < EvaluationOrder.Length; i++) {
                InitializeAxis(EvaluationOrder[i], seconds);
            }
            _initialized = true;
            ApplyPose();
            return;
        }
        for (int i = 0; i < EvaluationOrder.Length; i++) {
            EvaluateAxis(EvaluationOrder[i], seconds);
        }
        ApplyPose();
    }

    void InitializeAxis(int axis, float seconds) {
        int maximum = _data.rotationMax[axis];
        int rate = _data.rotationRate[axis];
        if (maximum <= 0 || rate <= 0) {
            _currentMax[axis] = -1f;
            return;
        }
        _currentMax[axis] = _data.randomMax ? RandomMaximum(maximum) : maximum;
        _cycleDeltaTime[axis] = _currentMax[axis] * 4f / rate;
        _currentCycleTime[axis] = _data.randomStart
                ? _random.Next(1000) / 1000f
                : seconds;
    }

    float RandomMaximum(int maximum) {
        int first = _random.Next(maximum);
        int second = _random.Next(maximum);
        return unchecked(first * second) % maximum;
    }

    void EvaluateAxis(int axis, float seconds) {
        float currentMaximum = _currentMax[axis];
        if (currentMaximum <= 0f) {
            return;
        }
        int maximum = _data.rotationMax[axis];
        int rate = _data.rotationRate[axis];
        float acceleration = _data.accelRatio[axis];
        _currentCycleTime[axis] += seconds;
        float threshold = _cycleDeltaTime[axis] * 4f
                / (acceleration * maximum / currentMaximum);
        if (_currentCycleTime[axis] >= threshold) {
            // Native subtracts one threshold and leaves the pose unchanged on this tick.
            _currentCycleTime[axis] -= threshold;
            if (_data.randomMax) {
                float first = Mathf.Clamp(_random.Next(100) / 200f, 0.2f, 0.4f);
                float second = Mathf.Clamp(_random.Next(100) / 200f, 0f, 0.5f);
                currentMaximum = maximum * (first + second);
            } else {
                currentMaximum = maximum;
            }
            _currentMax[axis] = currentMaximum;
            _cycleDeltaTime[axis] = currentMaximum * 4f / rate;
            return;
        }
        float angle = _currentCycleTime[axis] * acceleration * Mathf.PI
                * (maximum / currentMaximum) / _cycleDeltaTime[axis];
        _rotation[axis] = _originRotation[axis]
                + (int)(Mathf.Sin(angle) * currentMaximum);
    }

    void ApplyPose() {
        transform.localRotation = Quaternion.Euler(
                -360f * _rotation[0] / 65536f,
                360f * _rotation[1] / 65536f,
                -360f * _rotation[2] / 65536f);
    }
}
