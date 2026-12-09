using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// High Elf CalculateStaticMeshLighting local-light stage.
/// Positions are Unity metres; Unreal coordinates are converted as (y,z,x)/uu.
/// The serialized color stream supplies alpha and masks, not final RGB.
/// </summary>
public static class L2StaticMeshLocalLighting
{
    [Serializable]
    public sealed class LightData
    {
        public int @ref;
        public string name;
        public float[] location;
        public int[] rotation;
        public float[] direction;
        public float radius;
        public float authoredRadius;
        public float brightness;
        public int hue;
        public int saturation;
        public int effect;
        public int type;
        public int lightType;
        public int cone;
        public float[] color;
    }

    [Serializable]
    public sealed class RecordData
    {
        public int lightRef;
        public string light;
        public int[] mask;
        public int tailValue;
    }

    public sealed class BakeStats
    {
        public int samples;
        public int enabledSamples;
    }

    public static Color32[] Bake(
            Mesh sourceMesh,
            Transform transform,
            int[] remap,
            int[] bakedBgra,
            RecordData[] records,
            IReadOnlyDictionary<int, LightData> lights,
            float uuPerMeter,
            float ownerLightIntensity,
            BakeStats stats,
            Vector3[] rawPositions,
            Vector3[] rawNormals,
            float[] unrealLocation,
            int[] unrealRotation,
            float unrealDrawScale,
            float[] unrealScale3D)
    {
        Vector3[] vertices = sourceMesh.vertices;
        Vector3[] normals = sourceMesh.normals;
        if (normals.Length != vertices.Length)
            throw new InvalidOperationException(sourceMesh.name + " has no matching normal stream");

        int count = vertices.Length;
        int[] r = new int[count];
        int[] g = new int[count];
        int[] b = new int[count];
        Vector3[] worldPositions = new Vector3[count];
        Vector3[] worldNormals = new Vector3[count];
        bool rawIdentity = CanUseRawIdentity(
                remap, rawPositions, rawNormals, unrealLocation, unrealRotation);
        float draw = unrealDrawScale == 0f ? 1f : unrealDrawScale;
        float[] scale = unrealScale3D != null && unrealScale3D.Length >= 3
            ? unrealScale3D
            : new[] { 1f, 1f, 1f };
        for (int i = 0; i < count; i++)
        {
            if (rawIdentity)
            {
                int sourceVertex = remap[i];
                // Avoid UU -> metres -> UU rounding. This is the native matrix order:
                // local * drawScale * drawScale3D + location, then normalize the normal.
                worldPositions[i] = RawPosition(
                        rawPositions[sourceVertex], unrealLocation, draw, scale);
                worldNormals[i] = RawNormal(rawNormals[sourceVertex], draw, scale).normalized;
            }
            else
            {
                worldPositions[i] = transform.TransformPoint(vertices[i]);
                worldNormals[i] = transform.TransformDirection(normals[i]).normalized;
            }
        }

        if (records != null)
        {
            float ownerScale = ownerLightIntensity * 0.5f;
            for (int recordIndex = 0; recordIndex < records.Length; recordIndex++)
            {
                RecordData record = records[recordIndex];
                if (record == null || !lights.TryGetValue(record.lightRef, out LightData light))
                    continue;
                // FDynamicLight::Update leaves the LightType=6 (LT_BackdropLight)
                // brightness multiplier at zero. SampleIntensity remains generic.
                if (light.lightType == 6)
                    continue;
                Vector3 lightPosition = rawIdentity
                    ? RawVector(light.location)
                    : UnrealPosition(light.location, uuPerMeter);
                Vector3 lightDirection = rawIdentity
                    ? RawVector(light.direction).normalized
                    : UnrealDirection(light.direction);
                float radius = rawIdentity ? light.radius : light.radius / uuPerMeter;
                for (int vertex = 0; vertex < count; vertex++)
                {
                    int sourceVertex = remap[vertex];
                    if (!MaskEnabled(record.mask, sourceVertex))
                        continue;
                    if (stats != null)
                        stats.enabledSamples++;
                    float intensity = SampleIntensity(
                            light.type, lightPosition, lightDirection, radius, light.cone,
                            worldPositions[vertex], worldNormals[vertex]);
                    if (stats != null)
                        stats.samples++;
                    r[vertex] = Math.Min(255, r[vertex] + UnitByte(light.color[0] * ownerScale * intensity));
                    g[vertex] = Math.Min(255, g[vertex] + UnitByte(light.color[1] * ownerScale * intensity));
                    b[vertex] = Math.Min(255, b[vertex] + UnitByte(light.color[2] * ownerScale * intensity));
                }
            }
        }

        var result = new Color32[count];
        int sourceCount = bakedBgra == null ? 0 : bakedBgra.Length / 4;
        for (int vertex = 0; vertex < count; vertex++)
        {
            int sourceVertex = remap[vertex];
            int at = sourceVertex * 4;
            byte alpha = sourceVertex >= 0 && sourceVertex < sourceCount
                ? (byte)bakedBgra[at + 3]
                : (byte)255;
            result[vertex] = new Color32(
                    (byte)r[vertex],
                    (byte)g[vertex],
                    (byte)b[vertex],
                    alpha);
        }
        return result;
    }

    static bool CanUseRawIdentity(
            int[] remap,
            Vector3[] rawPositions,
            Vector3[] rawNormals,
            float[] unrealLocation,
            int[] unrealRotation)
    {
        if (rawPositions == null || rawNormals == null
                || rawPositions.Length != rawNormals.Length
                || unrealLocation == null || unrealLocation.Length < 3)
            return false;
        if (unrealRotation != null)
        {
            for (int i = 0; i < unrealRotation.Length; i++)
            {
                if (unrealRotation[i] != 0)
                    return false;
            }
        }
        for (int i = 0; i < remap.Length; i++)
        {
            if (remap[i] < 0 || remap[i] >= rawPositions.Length)
                return false;
        }
        return true;
    }

    static Vector3 RawPosition(Vector3 local, float[] location, float draw, float[] scale)
    {
        return new Vector3(
                local.x * draw * scale[0] + location[0],
                local.y * draw * scale[1] + location[1],
                local.z * draw * scale[2] + location[2]);
    }

    static Vector3 RawNormal(Vector3 local, float draw, float[] scale)
    {
        return new Vector3(
                local.x * draw * scale[0],
                local.y * draw * scale[1],
                local.z * draw * scale[2]);
    }

    static Vector3 RawVector(float[] value)
    {
        return new Vector3(value[0], value[1], value[2]);
    }

    public static float SampleIntensity(
            int type,
            Vector3 lightPosition,
            Vector3 lightDirection,
            float radius,
            int cone,
            Vector3 worldPosition,
            Vector3 worldNormal)
    {
        if (type == 0x13)
        {
            float directionalDot = Dot(lightDirection, worldNormal);
            return directionalDot >= 0f ? 0f : directionalDot * -2f;
        }

        Vector3 delta = lightPosition - worldPosition;
        float dot = (worldNormal.y * delta.y + worldNormal.x * delta.x) + worldNormal.z * delta.z;
        if (type == 0x11)
        {
            float planarSquared = delta.y * delta.y + delta.x * delta.x;
            float distanceSquared = delta.z * delta.z + planarSquared;
            float distance = Mathf.Sqrt(distanceSquared);
            if (radius <= distance)
                return 0f;
            float attenuation = 1f - planarSquared / (radius * radius);
            return 2f * Mathf.Max(0f, attenuation);
        }

        float distanceSquaredAll = (delta.y * delta.y + delta.x * delta.x) + delta.z * delta.z;
        float distanceAll = Mathf.Sqrt(distanceSquaredAll);
        if (type == 0x0D)
        {
            if (dot <= 0f || radius <= distanceAll)
                return 0f;
            return 2f * Mathf.Sqrt(1.02f - distanceAll / radius);
        }
        if (type == 0x14)
        {
            float radiusSquared = radius * radius;
            if (dot <= 0f || radiusSquared <= distanceSquaredAll)
                return 0f;
            return 2f * (1.02f - distanceSquaredAll / radiusSquared);
        }

        float baseIntensity = GenericBase(radius, distanceAll, dot);
        if (type != 0x0C && type != 0x08)
            return baseIntensity;
        if (baseIntensity <= 0f)
            return 0f;

        float cosine = (float)(1.0 - (double)cone * 0.00390625);
        float inverseOneMinusCosine = (float)(1.0 / (1.0 - (double)cosine));
        float coneDot = ((-delta.y * lightDirection.y) + (-delta.x * lightDirection.x))
                + (-delta.z * lightDirection.z);
        if (coneDot <= 0f)
            return 0f;
        float coneDotSquared = coneDot * coneDot;
        float cutoff = cosine * cosine * distanceSquaredAll;
        if (coneDotSquared <= cutoff)
            return 0f;
        float coneFactor = coneDot * inverseOneMinusCosine / distanceAll
                - inverseOneMinusCosine * cosine;
        return coneFactor * coneFactor * baseIntensity;
    }

    static float GenericBase(float radius, float distance, float dot)
    {
        if (dot <= 0f || radius < distance)
            return 0f;
        float t = distance / radius;
        float n = dot / radius;
        float threeT = t * 3f;
        float numerator = ((t + t) * t * t - threeT * t) + 1f;
        float attenuation = numerator / t;
        float result = Mathf.Abs(n) * attenuation;
        return result + result;
    }

    static int UnitByte(float value)
    {
        int converted = (int)(value * 255f);
        return converted < 0 ? 0 : converted >= 255 ? 255 : converted;
    }

    static bool MaskEnabled(int[] mask, int sourceVertex)
    {
        if (sourceVertex < 0 || mask == null)
            return false;
        int byteIndex = sourceVertex >> 3;
        return byteIndex < mask.Length && (mask[byteIndex] & (1 << (sourceVertex & 7))) != 0;
    }

    static float Dot(Vector3 a, Vector3 b)
    {
        return (a.y * b.y + a.x * b.x) + a.z * b.z;
    }

    static Vector3 UnrealPosition(float[] value, float uu)
    {
        return new Vector3(value[1], value[2], value[0]) / uu;
    }

    static Vector3 UnrealDirection(float[] value)
    {
        return new Vector3(value[1], value[2], value[0]).normalized;
    }
}
