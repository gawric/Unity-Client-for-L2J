#ifndef L2_FX_PTDU_NORMAL_INCLUDED
#define L2_FX_PTDU_NORMAL_INCLUDED

// USpriteEmitter::FillVertexBuffer — UseDirectionAs=PTDU_Normal (runtime value 2).
// Quad lies in the plane perpendicular to the particle Normal.
// _SurfaceNormals is Unity object space (UE (x,y,z) → Unity (x,z,y)).
// Default Normal is UE local (0,0,1) → Unity local (0,1,0).
// PTRS_Actor is the owner GameObject TRS (GetObjectToWorldMatrix), same as mesh.

float3 L2FxPTDU_Normal_ResolveWS(float3 surfaceNormalMaterial)
{
    float3 localNormal = dot(surfaceNormalMaterial, surfaceNormalMaterial) > 1e-6
        ? surfaceNormalMaterial
        : float3(0.0, 1.0, 0.0);
    float3 normalWS = mul((float3x3)GetObjectToWorldMatrix(), localNormal);
    return dot(normalWS, normalWS) > 1e-6 ? normalize(normalWS) : float3(0.0, 1.0, 0.0);
}

void L2FxPTDU_Normal_ResolveBasisWS(
    float3 normalWS,
    out float3 upWS,
    out float3 rightWS)
{
    // Direction.GetNonParallel(), with UE (x,y,z) -> Unity (x,z,y):
    // UE returns (0,1,0) when abs(x)>abs(y) || abs(z)>abs(y), else (1,0,0).
    float3 nonParallelWS = abs(normalWS.x) > abs(normalWS.z) || abs(normalWS.y) > abs(normalWS.z)
        ? float3(0.0, 0.0, 1.0)
        : float3(1.0, 0.0, 0.0);
    // UE(x,y,z)->Unity(x,z,y) is a reflection: M(a^b)=-cross(Ma,Mb).
    // Preserve native Up=(Direction^GetNonParallel), Right=SafeNormal(Direction^Up).
    upWS = -normalize(cross(normalWS, nonParallelWS));
    rightWS = -normalize(cross(normalWS, upWS));
}

float3 L2FxPTDU_Normal_PositionWS(
    float3 centerWS,
    float2 quadXY,
    float sizeXM,
    float sizeYM,
    float3 surfaceNormalMaterial,
    float spinRadians)
{
    float3 normalWS = L2FxPTDU_Normal_ResolveWS(surfaceNormalMaterial);
    float3 upWS;
    float3 rightWS;
    L2FxPTDU_Normal_ResolveBasisWS(normalWS, upWS, rightWS);

    // USpriteEmitter rotates both Up and Right around Direction. Our axis swap
    // UE(x,y,z)->Unity(x,z,y) is a reflection, so its signed angle is negated.
    float sine;
    float cosine;
    sincos(-spinRadians, sine, cosine);
    upWS = upWS * cosine + cross(normalWS, upWS) * sine;
    rightWS = rightWS * cosine + cross(normalWS, rightWS) * sine;
    return centerWS
        + rightWS * (quadXY.x * sizeXM)
        + upWS * (quadXY.y * sizeYM);
}

float3 L2FxPTDU_Normal_PositionWS(
    float3 centerWS,
    float2 quadXY,
    float sizeXM,
    float sizeYM,
    float3 surfaceNormalMaterial)
{
    return L2FxPTDU_Normal_PositionWS(
        centerWS, quadXY, sizeXM, sizeYM, surfaceNormalMaterial, 0.0);
}

#endif
