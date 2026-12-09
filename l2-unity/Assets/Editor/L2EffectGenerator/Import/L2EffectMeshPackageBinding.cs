#if UNITY_EDITOR
using System.Collections.Generic;

public sealed class L2EffectMeshPackageBinding
{
    public List<string> TextureNames = new List<string>();
    // Direct Texture slots in the authoritative StaticMesh Materials[i] order.
    // PSK MATT order is exporter-dependent and must not drive submesh materials.
    public List<string> DirectTextureSlots = new List<string>();
    public List<string> TextureReferences = new List<string>();
    public int SectionCount;
    public bool TwoSided;
    public bool UseVertexColor;
}
#endif
