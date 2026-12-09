using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Starts persistent map-owned UNR streams without an L2Particle cast loop
/// or a scheduled destroy. Host ownership keeps respawning for the scene lifetime.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2MapEffectBootstrap : MonoBehaviour
{
    static readonly int DistanceFogId = Shader.PropertyToID("_L2FxDistanceFog");
    static readonly int RefractionId = Shader.PropertyToID("_Refraction");
    [SerializeField] List<ParticleGroupV2> externallyParentedGroups = new List<ParticleGroupV2>();
    bool requiresRefractionSceneColor;
    bool refractionCallbackSubscribed;

    /// <summary>
    /// Keeps effects attached to movable map actors under the map bootstrap's control.
    /// Their hierarchy belongs to the movable, but their lifetime still belongs to the map.
    /// </summary>
    public void RegisterExternallyParentedEffects(Component actor)
    {
        if (actor == null)
            return;

        ParticleGroupV2[] groups = actor.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null && !externallyParentedGroups.Contains(groups[i]))
                externallyParentedGroups.Add(groups[i]);
        }
    }

    void Start()
    {
        ParticleGroupV2[] childGroups = GetComponentsInChildren<ParticleGroupV2>(true);
        var groups = new List<ParticleGroupV2>(childGroups);
        for (int i = 0; i < externallyParentedGroups.Count; i++)
        {
            ParticleGroupV2 group = externallyParentedGroups[i];
            if (group != null && !groups.Contains(group))
                groups.Add(group);
        }

        requiresRefractionSceneColor = HasRefraction(groups.ToArray());
        if (requiresRefractionSceneColor)
        {
            SubscribeRefractionSceneColor();
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
                EnableRefractionSceneColor(default, cameras[i]);
            Debug.Log("[L2Fx] Enabled opaque scene texture for native sprite refraction.");
        }

        for (int i = 0; i < groups.Count; i++)
            EnsureStarted(groups[i]);
    }

    void OnEnable()
    {
        if (requiresRefractionSceneColor)
            SubscribeRefractionSceneColor();
    }

    void OnDisable()
    {
        if (!refractionCallbackSubscribed)
            return;
        RenderPipelineManager.beginCameraRendering -= EnableRefractionSceneColor;
        refractionCallbackSubscribed = false;
    }

    void SubscribeRefractionSceneColor()
    {
        if (refractionCallbackSubscribed)
            return;
        // beginCameraRendering also covers cameras created after this map starts.
        RenderPipelineManager.beginCameraRendering += EnableRefractionSceneColor;
        refractionCallbackSubscribed = true;
    }

    /// <summary>Starts a visible stream, including after an event, zone or season hide/show transition.</summary>
    public static void EnsureStarted(Component part)
    {
        if (part == null)
            return;

        ParticleGroupV2 group = part.GetComponent<ParticleGroupV2>();
        if (group == null || !group.isActiveAndEnabled || !group.MapStateVisible)
            return;

        // This method is called only by initial Start and actual hide/show edges.
        // A static instance-ID set prevented legitimate restarts after reactivation.
        EnableDistanceFog(group);
        group.BindAuthoredTiming();
        group.BindHostOwnedEmission();
        group.Setup(null, null);
        group.PlayPart();
    }

    static bool HasRefraction(ParticleGroupV2[] groups)
    {
        for (int i = 0; i < groups.Length; i++)
        {
            Renderer[] renderers = groups[i].GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] materials = renderers[r].sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    Material material = materials[m];
                    if (material != null && material.HasProperty(RefractionId)
                            && material.GetFloat(RefractionId) > 0.5f)
                        return true;
                }
            }
        }
        return false;
    }

    static void EnableRefractionSceneColor(ScriptableRenderContext context, Camera camera)
    {
        if (camera == null)
            return;
        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        data.requiresColorTexture = true;
    }

    static void EnableDistanceFog(ParticleGroupV2 group)
    {
        Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] materials = renderers[i].sharedMaterials;
            for (int j = 0; j < materials.Length; j++)
            {
                Material material = materials[j];
                if (material != null && material.HasProperty(DistanceFogId))
                    material.SetFloat(DistanceFogId, 1f);
            }
        }
    }
}
