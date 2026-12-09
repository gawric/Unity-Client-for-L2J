using UnityEngine;

/// <summary>
/// Authored UNR light values. The Unity Light is deliberately disabled because
/// the same source is already present in the BSP and StaticMesh baked lighting.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2MapLightSource : MonoBehaviour {
    public int sourceRef;
    public string sourceName;
    public float[] unrealLocation;
    public int[] unrealRotation;
    public float[] unrealDirection;
    public float authoredRadius;
    public float sampledRadius;
    public float brightness;
    public int hue;
    public int saturation;
    public int effect;
    public int sampleType;
    public int lightType;
    public int cone;
    public Color lightPlane;
}
