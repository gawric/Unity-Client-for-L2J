using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class L2LobbySceneFile
{
    public int format;
    public List<L2LobbySceneData> scenes;
}

[Serializable]
public sealed class L2LobbySceneData
{
    public int @ref;
    public string name;
    public string tag;
    public int id;
    public bool looping;
    public float totalDuration;
    public List<L2LobbyActionData> actions;
}

[Serializable]
public sealed class L2LobbyActionData
{
    public int @ref;
    public string name;
    public string className;
    public int intPointRef;
    public L2LobbyPoseData from;
    public L2LobbyPoseData to;
    public float duration;
    public int pathStyle;
    public float[] startControlPoint;
    public float[] endControlPoint;
    public bool constantPathVelocity;
    public float pathVelocity;
    public List<L2LobbySubActionData> subActions;
}

[Serializable]
public sealed class L2LobbyPoseData
{
    public float[] location;
    public int[] rotation;
    public float yawDegrees;
    public float pitchDegrees;
    public float rollDegrees;
}

[Serializable]
public sealed class L2LobbySubActionData
{
    public int @ref;
    public string name;
    public string className;
    public float delay;
    public float duration;
    public bool fadeOut;
    public L2LobbyRangeData fov;
    public L2LobbyRangeData sceneSpeed;
}

[Serializable]
public sealed class L2LobbyRangeData
{
    public float Min;
    public float Max;
}

/// <summary>Plays the original UNR SceneManager tracks, including the UE2 widescreen projection.</summary>
[DisallowMultipleComponent]
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public sealed class L2LobbyCamera : MonoBehaviour
{
    const float UuPerMeter = 52.5f;

    [SerializeField] string _initialTag = "Default_initial_Warp";
    [SerializeField] L2LobbySceneData[] _scenes = Array.Empty<L2LobbySceneData>();

    Camera _camera;
    L2LobbySceneData _active;
    float _elapsed;
    [SerializeField] float _fov = 50f;
    float _fade;
    float _projectionAspect = -1f;
    readonly Dictionary<int, float> _fovStarts = new Dictionary<int, float>();

    public string ActiveTag => _active != null ? _active.tag : string.Empty;
    public L2LobbySceneData[] Scenes => (L2LobbySceneData[])_scenes.Clone();
    public float AuthoredFov => _fov;
    public float Elapsed => _elapsed;

    public void Configure(L2LobbySceneData[] scenes, string initialTag)
    {
        _scenes = scenes ?? Array.Empty<L2LobbySceneData>();
        _initialTag = string.IsNullOrEmpty(initialTag) ? "Default_initial_Warp" : initialTag;
        EnsureCamera();
        _active = null;
        _elapsed = 0f;
        _fade = 0f;
        _fov = 50f;
        _fovStarts.Clear();
        // A newly built editor scene must already frame the selection screen before Play is pressed.
        L2LobbySceneData initial = Find(_initialTag);
        if (initial != null && initial.actions != null && initial.actions.Count > 0)
        {
            L2LobbyActionData action = initial.actions[0];
            ApplyPose(action.to != null ? action.to : action.from);
            foreach (L2LobbySubActionData sub in action.subActions)
            {
                if (sub.className == "SubActionFOV" && sub.fov != null && sub.fov.Max > 0f)
                    _fov = sub.fov.Max;
            }
        }
        ApplyProjection(true);
    }

    void OnEnable()
    {
        EnsureCamera();
        if (Application.isPlaying && _scenes.Length > 0)
            Play(_initialTag);
        else
            ApplyProjection(true);
    }

    void Update()
    {
        if (!Application.isPlaying || _active == null)
            return;

        _elapsed += Time.deltaTime;
        float length = SceneLength(_active);
        if (_active.looping && length > 0f)
            _elapsed %= length;
        Evaluate(_active, Mathf.Min(_elapsed, length));
        ApplyProjection(false);
    }

    public void Play(string tag)
    {
        L2LobbySceneData next = Find(tag);
        if (next == null)
            throw new ArgumentException("Lobby SceneManager is missing: " + tag, nameof(tag));
        _active = next;
        _elapsed = 0f;
        _fov = 50f;
        _fade = 0f;
        _fovStarts.Clear();
        EnsureCamera();
        Evaluate(next, 0f);
        ApplyProjection(true);
    }

    L2LobbySceneData Find(string tag)
    {
        foreach (L2LobbySceneData scene in _scenes)
        {
            if (scene != null && string.Equals(scene.tag, tag, StringComparison.OrdinalIgnoreCase))
                return scene;
        }
        return null;
    }

    void Evaluate(L2LobbySceneData scene, float time)
    {
        float actionStart = 0f;
        L2LobbyActionData current = null;
        L2LobbyActionData previous = null;
        float progress = 1f;
        foreach (L2LobbyActionData action in scene.actions)
        {
            if (action == null)
                continue;
            float duration = Mathf.Max(0f, action.duration);
            previous = current;
            current = action;
            progress = duration > 0f ? Mathf.Clamp01((time - actionStart) / duration) : 1f;
            if (time <= actionStart + duration)
                break;
            actionStart += duration;
        }
        if (current != null)
            ApplyAction(current, previous, progress);

        _fade = 0f;
        actionStart = 0f;
        foreach (L2LobbyActionData action in scene.actions)
        {
            if (action == null)
                continue;
            foreach (L2LobbySubActionData sub in action.subActions)
            {
                float begin = actionStart + sub.delay;
                if (time < begin)
                    continue;
                float t = sub.duration > 0f ? Mathf.Clamp01((time - begin) / sub.duration) : 1f;
                if (sub.className == "SubActionFOV" && sub.fov != null)
                {
                    if (!_fovStarts.ContainsKey(sub.@ref))
                        _fovStarts[sub.@ref] = _fov;
                    float from = sub.fov.Min > 0f ? sub.fov.Min : _fovStarts[sub.@ref];
                    _fov = Mathf.Clamp(Mathf.Lerp(from, sub.fov.Max, t), 1f, 170f);
                }
                else if (sub.className == "SubActionFade")
                {
                    _fade = sub.fadeOut ? Mathf.Lerp(0f, 1f, t) : Mathf.Lerp(1f, 0f, t);
                }
            }
            actionStart += Mathf.Max(0f, action.duration);
        }
    }

    void ApplyAction(L2LobbyActionData action, L2LobbyActionData previous, float progress)
    {
        if (action.to == null)
            return;
        L2LobbyPoseData from = action.from ?? action.to;
        Vector3 position;
        if (action.className == "ActionMoveCamera" && action.pathStyle == 1 && previous != null)
        {
            Vector3 p0 = Position(from);
            Vector3 p1 = p0 + Offset(previous.startControlPoint);
            Vector3 p2 = Position(action.to) + Offset(action.endControlPoint);
            Vector3 p3 = Position(action.to);
            float u = 1f - progress;
            position = u * u * u * p0 + 3f * u * u * progress * p1
                + 3f * u * progress * progress * p2 + progress * progress * progress * p3;
        }
        else
        {
            position = Vector3.LerpUnclamped(Position(from), Position(action.to), progress);
        }
        transform.localPosition = position;
        float yaw = Mathf.LerpAngle(from.yawDegrees, action.to.yawDegrees, progress);
        float pitch = Mathf.LerpAngle(Normalize(from.pitchDegrees), Normalize(action.to.pitchDegrees), progress);
        float roll = Mathf.LerpAngle(Normalize(from.rollDegrees), Normalize(action.to.rollDegrees), progress);
        transform.localRotation = Quaternion.Euler(-pitch, yaw, -roll);
    }

    void ApplyPose(L2LobbyPoseData pose)
    {
        if (pose == null)
            return;
        transform.localPosition = Position(pose);
        transform.localRotation = Quaternion.Euler(
            -Normalize(pose.pitchDegrees), pose.yawDegrees, -Normalize(pose.rollDegrees));
    }

    static Vector3 Position(L2LobbyPoseData pose)
    {
        float[] p = pose.location;
        return new Vector3(p[1], p[2], p[0]) / UuPerMeter;
    }

    static Vector3 Offset(float[] value)
    {
        return value != null && value.Length >= 3
            ? new Vector3(value[1], value[2], value[0]) / UuPerMeter : Vector3.zero;
    }

    static float Normalize(float degrees)
    {
        return Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }

    static float SceneLength(L2LobbySceneData scene)
    {
        float result = 0f;
        foreach (L2LobbyActionData action in scene.actions)
        {
            if (action != null)
                result += Mathf.Max(0f, action.duration);
        }
        return result;
    }

    void EnsureCamera()
    {
        if (_camera == null)
            _camera = GetComponent<Camera>();
    }

    public void RefreshProjection()
    {
        ApplyProjection(true);
    }

    void ApplyProjection(bool force)
    {
        EnsureCamera();
        if (_camera == null)
            return;
        float aspect = Mathf.Max(0.01f, _camera.aspect);
        if (!force && Mathf.Abs(aspect - _projectionAspect) < 0.0001f)
            return;
        _projectionAspect = aspect;

        // In the native High Elves lobby m00 remains at its 4:3 value on a wide
        // viewport, while m11/m00 reaches 16/9. The legacy CrumaTor formula instead
        // shrinks X to 0.75 and clips Y to 4/3, distorting both screen axes.
        float tangent = Mathf.Tan(_fov * Mathf.Deg2Rad * 0.5f);
        float xAspect = aspect > 4f / 3f ? 1f : Mathf.Clamp(4f / (3f * aspect), 0.2f, 1f);
        float yAspect = Mathf.Clamp(aspect, 0.26666668f, 16f / 9f);
        float near = _camera.nearClipPlane;
        float far = _camera.farClipPlane;
        var projection = Matrix4x4.identity;
        projection.m00 = xAspect / tangent;
        projection.m11 = yAspect / tangent;
        projection.m22 = -(far + near) / (far - near);
        projection.m23 = -2f * far * near / (far - near);
        projection.m32 = -1f;
        projection.m33 = 0f;
        // A custom matrix owns the complete projection. Setting fieldOfView here
        // makes Unity reapply its aspect policy to the already converted matrix.
        _camera.projectionMatrix = projection;
    }

    void OnGUI()
    {
        if (!Application.isPlaying || _fade <= 0.001f)
            return;
        int previousDepth = GUI.depth;
        Color previousColor = GUI.color;
        GUI.depth = -10000;
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(_fade));
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.depth = previousDepth;
    }
}
