using System;
using UnityEngine;

/// <summary>Serialized AL2MovableStaticMeshActor movement properties, in Unreal coordinates.</summary>
[Serializable]
public sealed class L2MovableStaticMeshData {
    public int seed;
    public int physics;
    public bool initialized;
    public bool randomStart;
    public bool randomMax;
    public bool rotatedTranslation;
    public float[] originLocation;
    public int[] originRotation;
    public float[] originScale;
    public float[] location;
    public int[] rotation;
    public float[] scale3d;
    public float drawScale;
    public float[] translationMax;
    public float[] translationRate;
    public float[] translationCurrent;
    public float[] translationMaxRatio;
    public int[] rotationMax;
    public int[] rotationRate;
    public float[] rotationCurrent;
    public float[] rotationMaxRatio;
    public float[] scaleMax;
    public float[] scaleRate;
    public float[] scaleCurrent;
    public float[] scaleMaxRatio;
}

/// <summary>
/// Native Physics=20 movement: three independent sinusoidal channels.
/// Runtime state remains in Unreal coordinates until it is applied to the Transform.
/// </summary>
public sealed class L2MovableStaticMeshActor : MonoBehaviour {
    const float TwoPi = 2f * Mathf.PI;

    [SerializeField] L2MovableStaticMeshData _data;
    [SerializeField] float _uuPerMeter;

    System.Random _random;
    Vector3[] _phases;
    Vector3[] _ratios;
    bool _initialized;
    Vector3 _location;
    Vector3 _rotation;
    Vector3 _scale;

    public L2MovableStaticMeshData Data => _data;

    public void Configure(L2MovableStaticMeshData data, float uuPerMeter) {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        if (uuPerMeter <= 0f) {
            throw new ArgumentOutOfRangeException(nameof(uuPerMeter));
        }
        _uuPerMeter = uuPerMeter;
    }

    void Awake() {
        if (_data == null || _uuPerMeter <= 0f) {
            enabled = false;
            return;
        }
        _random = new System.Random(_data.seed);
        _phases = new[] {
            Vector(_data.translationCurrent),
            Vector(_data.rotationCurrent),
            Vector(_data.scaleCurrent)
        };
        _ratios = new[] {
            Vector(_data.translationMaxRatio),
            Vector(_data.rotationMaxRatio),
            Vector(_data.scaleMaxRatio)
        };
        _initialized = _data.initialized;
        _location = Vector(_data.location);
        _rotation = Vector(_data.rotation);
        _scale = Vector(_data.scale3d);
        ApplyPose();
    }

    void Update() {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) {
            return;
        }
        if (!_initialized) {
            InitializeMovement();
            _initialized = true;
            ApplyPose();
            return;
        }

        Vector3 scaleDelta = Evaluate(2, seconds);
        if (!IsZero(scaleDelta)) {
            _scale = Vector(_data.originScale) + scaleDelta;
        }

        Vector3 rotationDelta = Evaluate(1, seconds);
        Vector3 translationDelta = Evaluate(0, seconds);
        if (_data.rotatedTranslation) {
            // The native code uses the actor's current rotation, before applying this tick.
            Vector3 unityDelta = Rotation(_rotation) * UnityTranslation(translationDelta);
            translationDelta = UnrealTranslation(unityDelta);
        }
        if (!IsWrappedZero(rotationDelta) || !IsZero(translationDelta)) {
            _location = Vector(_data.originLocation) + translationDelta;
            Vector3 originRotation = Vector(_data.originRotation);
            _rotation = new Vector3(
                    originRotation.x + (int)rotationDelta.x,
                    originRotation.y + (int)rotationDelta.y,
                    originRotation.z + (int)rotationDelta.z);
        }
        ApplyPose();
    }

    void InitializeMovement() {
        for (int channel = 0; channel < 3; channel++) {
            _ratios[channel] = Vector3.one;
            if (!_data.randomStart) {
                continue;
            }
            Vector3 max = Max(channel);
            Vector3 rate = Rate(channel);
            Vector3 phase = _phases[channel];
            for (int axis = 0; axis < 3; axis++) {
                float product = channel == 1
                        ? (float)((int)max[axis] * (int)rate[axis])
                        : max[axis] * rate[axis];
                phase[axis] = product * (float)_random.NextDouble();
            }
            _phases[channel] = phase;
        }
    }

    Vector3 Evaluate(int channel, float seconds) {
        Vector3 max = Max(channel);
        Vector3 rate = Rate(channel);
        if (channel == 1 ? IsWrappedZero(max) || IsWrappedZero(rate) : IsZero(max) || IsZero(rate)) {
            return Vector3.zero;
        }

        Vector3 phase = _phases[channel];
        Vector3 ratio = _ratios[channel];
        Vector3 result = Vector3.zero;
        for (int axis = 0; axis < 3; axis++) {
            float maximum = max[axis];
            float current = phase[axis];
            bool advances = channel == 1 ? maximum > 0f : maximum != 0f;
            current += advances ? rate[axis] * seconds / maximum : 0f;
            if (current >= 1f) {
                current -= Mathf.Floor(current);
                if (_data.randomMax) {
                    ratio[axis] = 0.5f + (float)_random.NextDouble() * 0.5f;
                }
            }
            phase[axis] = current;
            float wave = ratio[axis] * Mathf.Sin(current * TwoPi);
            float value;
            if (channel == 2) {
                float sign = wave == 0f ? 0f : Mathf.Sign(wave);
                value = maximum * (wave + sign) * 0.5f;
            } else {
                value = maximum * wave;
            }
            result[axis] = channel == 1 ? (int)value : value;
        }
        _phases[channel] = phase;
        _ratios[channel] = ratio;
        return result;
    }

    Vector3 Max(int channel) {
        switch (channel) {
            case 0: return Vector(_data.translationMax);
            case 1: return Vector(_data.rotationMax);
            default: return Vector(_data.scaleMax);
        }
    }

    Vector3 Rate(int channel) {
        switch (channel) {
            case 0: return Vector(_data.translationRate);
            case 1: return Vector(_data.rotationRate);
            default: return Vector(_data.scaleRate);
        }
    }

    void ApplyPose() {
        transform.localPosition = UnityTranslation(_location) / _uuPerMeter;
        transform.localRotation = Rotation(_rotation);
        float draw = _data.drawScale == 0f ? 1f : _data.drawScale;
        transform.localScale = new Vector3(draw * _scale.y, draw * _scale.z, draw * _scale.x);
    }

    static Vector3 UnityTranslation(Vector3 value) {
        return new Vector3(value.y, value.z, value.x);
    }

    static Vector3 UnrealTranslation(Vector3 value) {
        return new Vector3(value.z, value.x, value.y);
    }

    static Quaternion Rotation(Vector3 value) {
        return Quaternion.Euler(
                -360f * value.x / 65536f,
                360f * value.y / 65536f,
                -360f * value.z / 65536f);
    }

    static Vector3 Vector(float[] value) {
        return new Vector3(value[0], value[1], value[2]);
    }

    static Vector3 Vector(int[] value) {
        return new Vector3(value[0], value[1], value[2]);
    }

    static bool IsZero(Vector3 value) {
        return value.x == 0f && value.y == 0f && value.z == 0f;
    }

    static bool IsWrappedZero(Vector3 value) {
        return ((int)value.x & 0xffff) == 0
                && ((int)value.y & 0xffff) == 0
                && ((int)value.z & 0xffff) == 0;
    }
}
