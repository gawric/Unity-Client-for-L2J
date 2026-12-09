using UnityEngine;

/// <summary>
/// Keeps _L2HasSunMask on a static mesh whose TEXCOORD3 stream was baked
/// by the square builder. The flag lives on the renderer, not the shared material.
/// </summary>
[ExecuteAlways]
public sealed class L2SquareSunMask : MonoBehaviour
{
    static readonly int HasMaskId = Shader.PropertyToID("_L2HasSunMask");

    void OnEnable()
    {
        MeshRenderer renderer = GetComponent<MeshRenderer>();
        if (renderer == null)
            return;
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        L2StaticMeshActorLight actorLight = GetComponentInParent<L2StaticMeshActorLight>();
        block.SetFloat(HasMaskId, actorLight != null && !actorLight.sunAffect ? 0f : 1f);
        renderer.SetPropertyBlock(block);
    }
}
