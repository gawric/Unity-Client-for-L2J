using UnityEngine;

/// <summary>
/// bSunAffect and AmbientGlow from the map actor.
/// The flat color is the logged +0xD0 byte shifted right by 1.
/// AmbientGlow is kept on the actor and is not that byte.
/// </summary>
[ExecuteAlways]
public sealed class L2StaticMeshActorLight : MonoBehaviour
{
    public string mapActor;
    public bool sunAffect = true;
    public bool hasStaticMeshInstance = true;
    public bool unresolvedLighting;
    // A serialized instance rejected by the native vertex-count compatibility check.
    public bool rejectedSunInstance;
    public bool tree;
    public int ambientGlow = -1;
    public bool flatDiffuse;
    public Color flatDiffuseColor = Color.white;
    public bool instanceVertexColor;

    static readonly int DiffuseId = Shader.PropertyToID("_L2ActorDiffuse");
    static readonly int ColorId = Shader.PropertyToID("_L2ActorDiffuseColor");
    static readonly int InstanceColorId = Shader.PropertyToID("_L2InstanceColor");
    static readonly int HasSunMaskId = Shader.PropertyToID("_L2HasSunMask");
    static readonly int HasInstanceId = Shader.PropertyToID("_L2HasInstance");
    static readonly int SunAffectId = Shader.PropertyToID("_L2SunAffect");
    static readonly int UnlitFallbackId = Shader.PropertyToID("_L2UnlitFallback");
    static readonly int RejectedSunInstanceId = Shader.PropertyToID("_L2RejectedSunInstance");

    void OnEnable()
    {
        Apply();
    }

    public void Apply()
    {
        var block = new MaterialPropertyBlock();
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer renderer = renderers[i];
            renderer.GetPropertyBlock(block);
            block.SetFloat(HasSunMaskId, sunAffect && hasStaticMeshInstance ? 1f : 0f);
            block.SetFloat(HasInstanceId, hasStaticMeshInstance ? 1f : 0f);
            block.SetFloat(SunAffectId, sunAffect ? 1f : 0f);
            block.SetFloat(UnlitFallbackId, unresolvedLighting ? 1f : 0f);
            block.SetFloat(RejectedSunInstanceId, rejectedSunInstance ? 1f : 0f);
            if (flatDiffuse)
            {
                block.SetFloat(DiffuseId, 1f);
                block.SetColor(ColorId, flatDiffuseColor);
                block.SetFloat(InstanceColorId, 0f);
            }
            else if (instanceVertexColor)
            {
                block.SetFloat(DiffuseId, 0f);
                block.SetFloat(InstanceColorId, 1f);
            }
            else
            {
                block.SetFloat(DiffuseId, 0f);
                block.SetFloat(InstanceColorId, 0f);
            }
            renderer.SetPropertyBlock(block);
        }
    }
}
