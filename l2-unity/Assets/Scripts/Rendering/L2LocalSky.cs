using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UNR SkyZoneInfo BSP rendered in the existing L2 sky pass. The authored
/// geometry follows the camera at camera.position - SkyZoneInfo.Location.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class L2LocalSky : MonoBehaviour
{
    static readonly List<L2LocalSky> Active = new List<L2LocalSky>();

    [SerializeField] Camera _camera;
    [SerializeField] Vector3 _originUnreal;
    [SerializeField] float _uuPerMeter = 52.5f;
    [SerializeField] string _sourceZone;
    [SerializeField] float _texUPanSpeed = 0.2f;
    [SerializeField] float _texVPanSpeed = 0.2f;

    public Camera TargetCamera => _camera;
    public string SourceZone => _sourceZone;
    public Vector3 OriginUnreal => _originUnreal;
    public Vector3 OriginUnity => new Vector3(
        _originUnreal.y, _originUnreal.z, _originUnreal.x) / _uuPerMeter;
    public float TexUPanSpeed => _texUPanSpeed;
    public float TexVPanSpeed => _texVPanSpeed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active.Clear();
    }

    public void Configure(
        float[] location, float uuPerMeter, Camera camera, string sourceZone,
        float texUPanSpeed, float texVPanSpeed)
    {
        _originUnreal = location != null && location.Length >= 3
            ? new Vector3(location[0], location[1], location[2])
            : Vector3.zero;
        _uuPerMeter = uuPerMeter > 0f ? uuPerMeter : 52.5f;
        _camera = camera;
        _sourceZone = sourceZone;
        _texUPanSpeed = texUPanSpeed;
        _texVPanSpeed = texVPanSpeed;
        SnapToCamera();
    }

    void OnEnable()
    {
        if (!Active.Contains(this))
            Active.Add(this);
        if (_camera == null)
            _camera = Camera.main;
        SnapToCamera();
    }

    void OnDisable()
    {
        Active.Remove(this);
    }

    void LateUpdate()
    {
        if (_camera == null)
            _camera = Camera.main;
        SnapToCamera();
    }

    void SnapToCamera()
    {
        if (_camera != null)
            transform.position = _camera.transform.position - OriginUnity;
    }

    public static bool IsActiveCamera(Camera camera)
    {
        if (camera == null)
            return false;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            L2LocalSky sky = Active[i];
            if (sky == null)
            {
                Active.RemoveAt(i);
                continue;
            }
            if (sky.isActiveAndEnabled && sky._camera == camera)
                return true;
        }
        return false;
    }
}
