using UnityEngine;

/// <summary>
/// Original Engine.Light corona. This is an additive sprite, not a Unity light:
/// baked BSP/StaticMesh illumination remains unchanged.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class L2MapCorona : MonoBehaviour {
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

    public static LayerMask DefaultOcclusionMask => LayerMask.GetMask(
            "Default", "Terrain", "StaticMesh", "Brush", "AllowWalk", "Deco",
            "Obstacle", "Unwalkable", "StaticMeshBuildings", "Entity", "Player");

    public float uuPerMeter = 52.5f;
    public float drawScale = 1f;
    public Vector3 drawScale3D = Vector3.one;
    public float minCoronaSize;
    public float maxCoronaSize = 1000f;
    public float coronaRotation;
    public float coronaRotationOffset;
    public float scaleGlow = 1f;
    public float authoredRadius;
    public float sampledRadius;
    public Color baseColor = Color.white;
    public LayerMask occlusionMask;

    MeshRenderer cachedRenderer;
    MaterialPropertyBlock propertyBlock;
    Camera occlusionCamera;
    float nextOcclusionCheck;
    bool lastOccluded;
    float bright;

    void OnEnable() {
        cachedRenderer = GetComponent<MeshRenderer>();
        propertyBlock = new MaterialPropertyBlock();
        if (occlusionMask.value == 0) {
            // Also enables the original check in scenes generated before this field existed.
            occlusionMask = DefaultOcclusionMask;
        }
        occlusionCamera = null;
        nextOcclusionCheck = 0f;
        lastOccluded = false;
        bright = 0f;
        ApplyProperties();
    }

    void OnWillRenderObject() {
        Camera camera = Camera.current != null ? Camera.current : Camera.main;
        if (camera == null) {
            return;
        }

        float uu = uuPerMeter > 0f ? uuPerMeter : 52.5f;
        Vector3 offset = transform.position - camera.transform.position;
        float distanceUE = offset.magnitude * uu;
        float distanceFactor = Mathf.Clamp(distanceUE / 1000f, 0.01f, 10f);
        bool inRange = authoredRadius <= 0f || sampledRadius <= 0f || distanceUE <= sampledRadius;
        bool visible = inRange && !IsOccluded(camera);
        float delta = Mathf.Min(1f, 3f * Mathf.Max(0f, Time.deltaTime));
        float step = delta * Mathf.Max(0f, scaleGlow);
        bright = Mathf.Clamp01(bright + (visible ? step : -step));

        bool nonSquare = !Mathf.Approximately(drawScale3D.x, drawScale3D.y) && drawScale3D.z > 0f;
        float angleBrightness = 1f;
        if (nonSquare) {
            // Parent axes after the UNR -> Unity basis conversion: forward=X, right=Y, up=Z.
            Transform parent = transform.parent;
            Vector3 right = parent != null ? parent.forward : Vector3.forward;
            Vector3 up = parent != null ? parent.right : Vector3.right;
            right.Normalize();
            up.Normalize();
            Vector3 front = Vector3.Cross(right, up).normalized;
            if (front.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f) {
                transform.rotation = Quaternion.LookRotation(front, up);
            }
            Vector3 view = offset.sqrMagnitude > 1e-8f ? offset.normalized : camera.transform.forward;
            angleBrightness = Mathf.Sqrt(Mathf.Max(0f,
                    (1f - Mathf.Abs(Vector3.Dot(view, right)))
                    * (1f - Mathf.Abs(Vector3.Dot(view, up)))));
        } else {
            transform.rotation = camera.transform.rotation;
            float angle = coronaRotation * 16384f * distanceFactor + coronaRotationOffset;
            if (!Mathf.Approximately(angle, 0f)) {
                transform.rotation = Quaternion.AngleAxis(angle * (360f / 65536f),
                        camera.transform.forward) * transform.rotation;
            }
        }

        float radiusX = Mathf.Clamp(drawScale * drawScale3D.x * distanceFactor * 512f,
                minCoronaSize, maxCoronaSize);
        float radiusY = Mathf.Clamp(drawScale * drawScale3D.y * distanceFactor * 512f,
                minCoronaSize, maxCoronaSize);
        transform.localScale = new Vector3(radiusX / uu, radiusY / uu, 1f);
        ApplyProperties(angleBrightness);
    }

    bool IsOccluded(Camera camera) {
        // FCoronaRender::IsOccluded reuses each result for a random 0.33..0.66 s.
        if (occlusionCamera == camera && Time.time < nextOcclusionCheck) {
            return lastOccluded;
        }
        occlusionCamera = camera;
        nextOcclusionCheck = Time.time + 0.33f + Random.value * 0.33f;
        lastOccluded = Physics.Linecast(camera.transform.position, transform.position,
                occlusionMask, QueryTriggerInteraction.Ignore);
        return lastOccluded;
    }

    void ApplyProperties(float angleBrightness = 1f) {
        if (cachedRenderer == null) {
            cachedRenderer = GetComponent<MeshRenderer>();
        }
        if (cachedRenderer == null) {
            return;
        }
        if (propertyBlock == null) {
            propertyBlock = new MaterialPropertyBlock();
        }
        cachedRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, baseColor);
        propertyBlock.SetFloat(BrightnessId, bright * angleBrightness);
        cachedRenderer.SetPropertyBlock(propertyBlock);
    }
}
