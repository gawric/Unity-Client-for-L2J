using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Camera-zone lookup in the original world BSP. Authored, non-terrain ZoneInfo
/// overrides static-mesh ambient and, when serialized, the global TimeEnv fog.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class L2ZoneEnvironment : MonoBehaviour {
    [Serializable]
    public sealed class ZoneFile {
        public int format;
        public float uuPerMeter;
        public ZoneRow[] zones;
        public NodeRow[] nodes;
    }

    [Serializable]
    public sealed class ZoneRow {
        public int slot;
        public int @ref;
        public string name;
        public string type;
        public float[] ambientVector;
        public string ambientVectorSource;
        public bool terrainZone;
        public bool distanceFog;
        public bool distanceFogColorSerialized;
        public float[] distanceFogColor;
        public float distanceFogStart;
        public float distanceFogEnd;
        public float[] location;
        public bool useDefaultMap = true;
        public float texUPanSpeed = 0.2f;
        public float texVPanSpeed = 0.2f;
    }

    [Serializable]
    public sealed class NodeRow {
        public float[] plane;
        public int back;
        public int front;
        public int[] zones;
    }

    static readonly List<L2ZoneEnvironment> Active = new List<L2ZoneEnvironment>();
    static readonly int StaticMeshAmbientId = Shader.PropertyToID("_L2StaticMeshAmbient");
    static readonly int FogColorId = Shader.PropertyToID("_L2FogColor");
    static readonly int FogEndId = Shader.PropertyToID("_L2FogEnd");
    static readonly int FogScaleId = Shader.PropertyToID("_L2FogScale");
    static readonly int FogEnableId = Shader.PropertyToID("_L2FogEnable");
    static int _lastLateUpdateFrame = -1;

    public TextAsset zoneFile;
    ZoneFile _data;

    public int ZoneCount => _data != null && _data.zones != null ? _data.zones.Length : 0;
    public int NodeCount => _data != null && _data.nodes != null ? _data.nodes.Length : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() {
        Active.Clear();
        _lastLateUpdateFrame = -1;
    }

    void OnEnable() {
        if (zoneFile != null) {
            Reload();
        }
        if (!Active.Contains(this)) {
            Active.Add(this);
        }
    }

    void OnDisable() {
        Active.Remove(this);
    }

    void LateUpdate() {
        if (_lastLateUpdateFrame == Time.frameCount) {
            return;
        }
        _lastLateUpdateFrame = Time.frameCount;
        ApplyCameraOverrides();
    }

    public void Reload() {
        if (zoneFile == null) {
            throw new InvalidOperationException(name + " has no zone-environments.json TextAsset");
        }
        _data = JsonUtility.FromJson<ZoneFile>(zoneFile.text);
        if (_data == null || _data.format != 1 || _data.uuPerMeter <= 0f
                || _data.zones == null || _data.nodes == null || _data.nodes.Length == 0) {
            throw new InvalidOperationException(zoneFile.name + " is not a valid zoneEnvironments format-1 file");
        }
        for (int i = 0; i < _data.zones.Length; i++) {
            ZoneRow zone = _data.zones[i];
            if (zone == null || zone.slot != i) {
                throw new InvalidOperationException(zoneFile.name + " has a missing or reordered BSP zone slot " + i);
            }
        }
    }

    /// <summary>Called after L2EnvWorldLut.PushGlobals and once after all Updates.</summary>
    public static void ApplyCameraOverrides() {
        if (Active.Count == 0) {
            return;
        }
        Camera camera = Camera.main;
        if (camera == null) {
            return;
        }
        Vector3 unityPosition = camera.transform.position;
        float hours = WorldClock.Instance != null ? WorldClock.Instance.WorldHours : 17f;
        for (int i = 0; i < Active.Count; i++) {
            L2ZoneEnvironment environment = Active[i];
            if (environment != null && environment.isActiveAndEnabled
                    && environment.TryApplyLocalEnvironment(unityPosition, hours)) {
                return;
            }
        }

        // Leaving an interior must restore TimeEnv even when the clock is held.
        L2EnvWorldLut.PushDistanceFog(hours);
        L2EnvWorldLut.PushStaticMeshAmbient(hours);
    }

    bool TryApplyLocalEnvironment(Vector3 unityPosition, float hours) {
        if (_data == null) {
            return false;
        }
        float uu = _data.uuPerMeter;
        var unreal = new Vector3(unityPosition.z, unityPosition.x, unityPosition.y) * uu;
        int slot = FindPositionZone(unreal);
        if (slot < 0 || slot >= _data.zones.Length) {
            return false;
        }
        ZoneRow zone = _data.zones[slot];
        if (zone == null || zone.terrainZone) {
            return false;
        }

        // RenderDoc cruna_4: StaticMeshActor3218 receives 57 >> 1 = 28 in
        // every channel. Its own actor zone is zero, so this is the camera's
        // authored interior environment, not a per-actor baked ambient.
        if (zone.ambientVectorSource == "SERIALIZED_MAP"
                && zone.ambientVector != null && zone.ambientVector.Length >= 3) {
            Shader.SetGlobalColor(StaticMeshAmbientId, new Color(
                    zone.ambientVector[0], zone.ambientVector[1], zone.ambientVector[2], 1f));
        } else {
            L2EnvWorldLut.PushStaticMeshAmbient(hours);
        }

        if (zone.distanceFog && zone.distanceFogColorSerialized
                && zone.distanceFogColor != null && zone.distanceFogColor.Length >= 3
                && zone.distanceFogEnd > zone.distanceFogStart) {
            float range = zone.distanceFogEnd - zone.distanceFogStart;
            Shader.SetGlobalColor(FogColorId, new Color(
                    zone.distanceFogColor[0], zone.distanceFogColor[1], zone.distanceFogColor[2], 1f));
            Shader.SetGlobalFloat(FogEndId, zone.distanceFogEnd / uu);
            Shader.SetGlobalFloat(FogScaleId, uu / range);
            Shader.SetGlobalFloat(FogEnableId, 1f);
        } else {
            L2EnvWorldLut.PushDistanceFog(hours);
        }
        return true;
    }

    int FindPositionZone(Vector3 position) {
        NodeRow[] nodes = _data.nodes;
        int index = 0;
        int guard = 0;
        while (index >= 0 && index < nodes.Length && guard++ < nodes.Length) {
            NodeRow node = nodes[index];
            if (node == null || node.plane == null || node.plane.Length < 4
                    || node.zones == null || node.zones.Length < 2) {
                return -1;
            }
            float side = node.plane[0] * position.x + node.plane[1] * position.y
                    + node.plane[2] * position.z - node.plane[3];
            if (side >= 0f) {
                if (node.front < 0) {
                    return node.zones[1];
                }
                index = node.front;
            } else {
                if (node.back < 0) {
                    return node.zones[0];
                }
                index = node.back;
            }
        }
        return -1;
    }
}
