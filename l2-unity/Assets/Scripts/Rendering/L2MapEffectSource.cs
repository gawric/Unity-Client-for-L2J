using UnityEngine;

/// <summary>Original map Emitter transform, including the unmodified 32-bit rotator.</summary>
[DisallowMultipleComponent]
public sealed class L2MapEffectSource : MonoBehaviour {
    public int sourceRef;
    public string sourceName;
    public float[] unrealLocation;
    public int[] unrealRotation;
    public int[] wrappedRotation;
    public float drawScale;
    public float[] unrealDrawScale3D;
    [Tooltip("Original Actor.TranslucentRenderPriority; Engine.Emitter defaults to -1.")]
    public int translucentRenderPriority = -1;
    public bool translucentRenderPrioritySerialized;
    [Tooltip("1: native map rendering. Other value: DrawScale explicitly applied as UParticleEmitter.Scale during generation.")]
    public float nativeSizeScale = 1f;
    public bool rotEmitter;
    public int[] rotPerSecond;
    public bool sunAffect;
    public bool sunAffectSerialized;
    public int[] currentUnrealRotation;

    void OnEnable() {
        currentUnrealRotation = CopyRotation(unrealRotation);
        ApplyRotation();
    }

    void Update() {
        if (!rotEmitter || rotPerSecond == null || rotPerSecond.Length < 3) {
            return;
        }
        if (currentUnrealRotation == null || currentUnrealRotation.Length < 3) {
            currentUnrealRotation = CopyRotation(unrealRotation);
        }
        float dt = Time.deltaTime;
        for (int i = 0; i < 3; i++) {
            // AEmitter::EmitterRotation adds cvttss2si(RotPerSecond * DeltaTime)
            // to the integer UE rotator on every tick; do not integrate in degrees.
            currentUnrealRotation[i] = unchecked(currentUnrealRotation[i]
                    + (int)(rotPerSecond[i] * dt));
        }
        ApplyRotation();
    }

    void ApplyRotation() {
        int[] value = currentUnrealRotation != null ? currentUnrealRotation : unrealRotation;
        transform.localRotation = Quaternion.Euler(
                -360f * (Element(value, 0) & 65535) / 65536f,
                 360f * (Element(value, 1) & 65535) / 65536f,
                -360f * (Element(value, 2) & 65535) / 65536f);
    }

    static int[] CopyRotation(int[] source) {
        return new[] { Element(source, 0), Element(source, 1), Element(source, 2) };
    }

    static int Element(int[] value, int index) {
        return value != null && value.Length > index ? value[index] : 0;
    }
}
