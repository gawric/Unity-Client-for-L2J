using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Replicates engine.dll AddLocationFromOtherEmitter (+0x170): at each tail spawn,
/// add the referenced emitter's live particle location in owner-relative UE space.
/// </summary>
[DisallowMultipleComponent]
public sealed class AddLocationFromOtherEmitterProvider : MonoBehaviour, IParticleSpawnLocationAddProvider
{
    private const float UuToUnityMeters = 1f / 52.5f;

    [Serializable]
    public sealed class Binding
    {
        public ParticleGroupV2 tailEmitter;
        public ParticleGroupV2 sourceEmitter;
        [Tooltip("UC RevolutionsPerSecondRange.Z on the source waterball.")]
        public float revolutionsPerSecondZ;
    }

    [SerializeField] private List<Binding> _bindings = new();

    private static readonly int StartLocationRangeXUcID = Shader.PropertyToID("_StartLocationRangeXUc");
    private static readonly int StartLocationRangeYUcID = Shader.PropertyToID("_StartLocationRangeYUc");
    private static readonly int StartLocationRangeZUcID = Shader.PropertyToID("_StartLocationRangeZUc");
    private static readonly int StartLocationOffsetUcID = Shader.PropertyToID("_StartLocationOffsetUc");
    private static readonly int StartVelocityRangeXUcID = Shader.PropertyToID("_StartVelocityRangeXUc");
    private static readonly int StartVelocityRangeYUcID = Shader.PropertyToID("_StartVelocityRangeYUc");
    private static readonly int StartVelocityRangeZUcID = Shader.PropertyToID("_StartVelocityRangeZUc");
    private static readonly int AccelerationUcID = Shader.PropertyToID("_AccelerationUc");
    private static readonly int VelocityLossRangeUcID = Shader.PropertyToID("_VelocityLossRangeUc");

    public bool ContainsTail(ParticleGroupV2 group)
    {
        if (group == null || _bindings == null)
        {
            return false;
        }

        for (int i = 0; i < _bindings.Count; i++)
        {
            Binding binding = _bindings[i];
            if (binding != null && binding.tailEmitter == group)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetSpawnLocationAddUe(EffectPart tailEmitter, float spawnTime, out Vector4 addUe)
    {
        addUe = Vector4.zero;
        if (tailEmitter == null || _bindings == null || _bindings.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < _bindings.Count; i++)
        {
            Binding binding = _bindings[i];
            if (binding == null || binding.tailEmitter != tailEmitter || binding.sourceEmitter == null)
            {
                continue;
            }

            // Native selects a particle from the source's active slots. In particular,
            // an invisible MaxParticles=1 source can be the moving origin of a trail.
            int spawnCounter = binding.tailEmitter.SpawnedTotal + 1;
            if (!binding.sourceEmitter.TryGetActiveParticleSpawnTime(
                    spawnCounter,
                    out float sourceSpawnTime))
            {
                return false;
            }

            float sourceAge = Mathf.Max(0f, spawnTime - sourceSpawnTime);
            if (!TryResolveSourceLocationUe(binding, sourceAge, out Vector3 locationUe))
            {
                return false;
            }

            if (Mathf.Abs(binding.revolutionsPerSecondZ) > 1e-6f)
            {
                // Preserve the existing waterball PTCS_Spray behavior: its absolute
                // world position must not be dragged by a later root rotation.
                Transform sourceTransform = ResolveSourceTransform(binding.sourceEmitter);
                Vector3 locationLocal = new Vector3(
                    locationUe.x,
                    locationUe.z,
                    locationUe.y) * UuToUnityMeters;
                Vector3 locationWorld = sourceTransform.TransformPoint(locationLocal);
                addUe = new Vector4(
                    locationWorld.x,
                    locationWorld.y,
                    locationWorld.z,
                    1f);
            }
            else
            {
                // MeshEmitter has no world-position override path. Ordinary UC
                // bindings are owner-relative UE offsets and must use w=0 so both
                // mesh and sprite shaders actually add the source location.
                addUe = new Vector4(locationUe.x, locationUe.y, locationUe.z, 0f);
            }

            return true;
        }

        return false;
    }

    static bool TryResolveSourceLocationUe(
        Binding binding,
        float sourceAge,
        out Vector3 locationUe)
    {
        locationUe = Vector3.zero;
        Material sourceMat = ResolveSourceMaterial(binding.sourceEmitter);
        if (sourceMat == null)
        {
            return false;
        }

        locationUe = ReadRangeMidVector(
            sourceMat,
            StartLocationRangeXUcID,
            StartLocationRangeYUcID,
            StartLocationRangeZUcID);
        locationUe += ReadVector3(sourceMat, StartLocationOffsetUcID);

        Vector3 velocityUe = ReadRangeMidVector(
            sourceMat,
            StartVelocityRangeXUcID,
            StartVelocityRangeYUcID,
            StartVelocityRangeZUcID);
        Vector3 accelerationUe = ReadVector3(sourceMat, AccelerationUcID);
        Vector3 velocityLossUe = ReadVector3(sourceMat, VelocityLossRangeUcID);
        locationUe += EvaluateDisplacementWithDrag(
            velocityUe,
            accelerationUe,
            velocityLossUe,
            sourceAge);

        if (Mathf.Abs(binding.revolutionsPerSecondZ) > 1e-6f)
        {
            locationUe = RotateAroundUcZ(
                locationUe,
                sourceAge * binding.revolutionsPerSecondZ * Mathf.PI * 2f);
        }

        // Zero is a valid particle location and must not disable the binding.
        return true;
    }

    static Vector3 EvaluateDisplacementWithDrag(
        Vector3 velocityUe,
        Vector3 accelerationUe,
        Vector3 velocityLossUe,
        float ageSeconds)
    {
        float t = Mathf.Max(0f, ageSeconds);
        return new Vector3(
            EvaluateDisplacementComponent(velocityUe.x, accelerationUe.x, velocityLossUe.x, t),
            EvaluateDisplacementComponent(velocityUe.y, accelerationUe.y, velocityLossUe.y, t),
            EvaluateDisplacementComponent(velocityUe.z, accelerationUe.z, velocityLossUe.z, t));
    }

    static float EvaluateDisplacementComponent(float velocity, float acceleration, float loss, float t)
    {
        if (loss <= 1e-6f)
        {
            return velocity * t + 0.5f * acceleration * t * t;
        }

        float terminalVelocity = acceleration / loss;
        return terminalVelocity * t +
               (velocity - terminalVelocity) * (1f - Mathf.Exp(-loss * t)) / loss;
    }

    static Material ResolveSourceMaterial(ParticleGroupV2 sourceEmitter)
    {
        if (sourceEmitter == null)
        {
            return null;
        }

        Material[] gpuMaterials = sourceEmitter.GpuMaterials;
        if (gpuMaterials != null)
        {
            for (int i = 0; i < gpuMaterials.Length; i++)
            {
                if (gpuMaterials[i] != null)
                {
                    return gpuMaterials[i];
                }
            }
        }

        Renderer renderer = sourceEmitter.GetComponentInChildren<Renderer>(true);
        return renderer != null ? renderer.sharedMaterial : null;
    }

    static Transform ResolveSourceTransform(ParticleGroupV2 sourceEmitter)
    {
        Renderer renderer = sourceEmitter.GetComponentInChildren<Renderer>(true);
        return renderer != null ? renderer.transform : sourceEmitter.transform;
    }

    static Vector3 ReadRangeMidVector(Material mat, int xId, int yId, int zId)
    {
        return new Vector3(
            ReadRangeMid(mat, xId),
            ReadRangeMid(mat, yId),
            ReadRangeMid(mat, zId));
    }

    static float ReadRangeMid(Material mat, int id)
    {
        if (mat == null || !mat.HasProperty(id))
        {
            return 0f;
        }

        Vector4 range = mat.GetVector(id);
        return (range.x + range.y) * 0.5f;
    }

    static Vector3 ReadVector3(Material mat, int id)
    {
        if (mat == null || !mat.HasProperty(id))
        {
            return Vector3.zero;
        }

        Vector4 value = mat.GetVector(id);
        return new Vector3(value.x, value.y, value.z);
    }

    static Vector3 RotateAroundUcZ(Vector3 v, float radians)
    {
        float c = Mathf.Cos(radians);
        float s = Mathf.Sin(radians);
        return new Vector3(
            v.x * c - v.y * s,
            v.x * s + v.y * c,
            v.z);
    }
}
