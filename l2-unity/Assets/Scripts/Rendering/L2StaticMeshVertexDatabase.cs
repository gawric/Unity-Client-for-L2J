using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Original UStaticMesh positions/normals exported from the client .usx files.
/// Arrays are Base64-packed little-endian float32 xyz values.
/// </summary>
public static class L2StaticMeshVertexDatabase
{
    // Matches ModelImporter.globalScale on the original StaticMeshes FBX assets.
    public const float StaticMeshFbxScale = 0.019f;

    [Serializable]
    public sealed class MapData
    {
        public int meshCount;
        public int exported;
        public MeshData[] meshes;
    }

    [Serializable]
    public sealed class MeshData
    {
        public string mesh;
        public int vertexCount;
        public string positions;
        public string normals;
        public string uv0;
        public string error;

        public Vector3[] DecodePositions()
        {
            return DecodeVectors(positions, vertexCount, true);
        }

        public Vector3[] DecodeNormals()
        {
            return DecodeVectors(normals, vertexCount, false);
        }

        public Vector3[] DecodeRawPositions()
        {
            return DecodeRaw(positions, vertexCount);
        }

        public Vector3[] DecodeRawNormals()
        {
            return DecodeRaw(normals, vertexCount);
        }

        public Vector2[] DecodeUv0()
        {
            byte[] bytes = Convert.FromBase64String(uv0 ?? "");
            if (bytes.Length != vertexCount * 8)
                return Array.Empty<Vector2>();
            var result = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                int p = i * 8;
                result[i] = new Vector2(
                    ReadSingleLittleEndian(bytes, p),
                    ReadSingleLittleEndian(bytes, p + 4));
            }
            return result;
        }

        public int LightingVertexCount
        {
            get { return lightingVertexCount > 0 && lightingVertexCount <= vertexCount
                ? lightingVertexCount : vertexCount; }
        }

        /// <summary>
        /// Maps high-detail render wedges to the second-index-stream vertices used
        /// by StaticMeshInstance colors and ActorStaticLight masks. Appended wedges
        /// are accepted only when position, normal and UV all match exactly.
        /// </summary>
        public int[] CreateLightingRemap()
        {
            int lightingCount = LightingVertexCount;
            var remap = new int[vertexCount];
            for (int i = 0; i < vertexCount; i++)
                remap[i] = i < lightingCount ? i : -1;
            if (lightingCount == vertexCount)
                return remap;

            Vector3[] positions = DecodeRawPositions();
            Vector3[] normals = DecodeRawNormals();
            Vector2[] uv = DecodeUv0();
            if (positions.Length != vertexCount || normals.Length != vertexCount
                || uv.Length != vertexCount)
                return null;

            var lightingVertices = new Dictionary<VertexKey, int>();
            for (int i = 0; i < lightingCount; i++)
            {
                var key = new VertexKey(positions[i], normals[i], uv[i]);
                if (!lightingVertices.ContainsKey(key))
                    lightingVertices.Add(key, i);
            }
            for (int i = lightingCount; i < vertexCount; i++)
            {
                var key = new VertexKey(positions[i], normals[i], uv[i]);
                if (!lightingVertices.TryGetValue(key, out int sourceVertex))
                    return null;
                remap[i] = sourceVertex;
            }
            return remap;
        }

        /// <summary>
        /// Selects the native stream layout per actor. Most instances store colors
        /// and masks for every render vertex; only a reduced stream uses the
        /// second-index-stream remap. Never reject the full-size layout merely
        /// because the same mesh also exposes a reduced lighting topology.
        /// </summary>
        public int[] CreateLightingRemap(int streamCount)
        {
            if (streamCount == vertexCount)
            {
                var identity = new int[vertexCount];
                for (int i = 0; i < identity.Length; i++)
                    identity[i] = i;
                return identity;
            }
            return streamCount == LightingVertexCount ? CreateLightingRemap() : null;
        }

        public int lightingVertexCount;

        readonly struct VertexKey : IEquatable<VertexKey>
        {
            readonly Vector3 position;
            readonly Vector3 normal;
            readonly Vector2 uv;

            public VertexKey(Vector3 position, Vector3 normal, Vector2 uv)
            {
                this.position = position;
                this.normal = normal;
                this.uv = uv;
            }

            public bool Equals(VertexKey other)
            {
                return position.Equals(other.position)
                    && normal.Equals(other.normal)
                    && uv.Equals(other.uv);
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = position.GetHashCode();
                    hash = hash * 397 ^ normal.GetHashCode();
                    return hash * 397 ^ uv.GetHashCode();
                }
            }
        }
    }

    public static MapData Parse(TextAsset asset)
    {
        if (asset == null)
            throw new ArgumentNullException(nameof(asset));
        MapData data = JsonUtility.FromJson<MapData>(asset.text);
        if (data == null || data.meshes == null)
            throw new InvalidOperationException("Invalid static-mesh vertex database: " + asset.name);
        return data;
    }

    static Vector3[] DecodeRaw(string encoded, int count)
    {
        byte[] bytes = Convert.FromBase64String(encoded ?? "");
        if (bytes.Length != count * 12)
            throw new InvalidOperationException(
                "Static-mesh vector buffer has " + bytes.Length + " bytes; expected " + (count * 12) + ".");

        var result = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            int p = i * 12;
            result[i] = new Vector3(
                ReadSingleLittleEndian(bytes, p),
                ReadSingleLittleEndian(bytes, p + 4),
                ReadSingleLittleEndian(bytes, p + 8));
        }
        return result;
    }

    static Vector3[] DecodeVectors(string encoded, int count, bool position)
    {
        byte[] bytes = Convert.FromBase64String(encoded ?? "");
        if (bytes.Length != count * 12)
            throw new InvalidOperationException(
                "Static-mesh vector buffer has " + bytes.Length + " bytes; expected " + (count * 12) + ".");

        var result = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            int p = i * 12;
            float x = ReadSingleLittleEndian(bytes, p);
            float y = ReadSingleLittleEndian(bytes, p + 4);
            float z = ReadSingleLittleEndian(bytes, p + 8);
            Vector3 converted = new Vector3(-x, z, y);
            result[i] = position
                ? converted * StaticMeshFbxScale
                : converted.normalized;
        }
        return result;
    }

    static float ReadSingleLittleEndian(byte[] bytes, int offset)
    {
        if (BitConverter.IsLittleEndian)
            return BitConverter.ToSingle(bytes, offset);
        var value = new byte[4];
        value[0] = bytes[offset + 3];
        value[1] = bytes[offset + 2];
        value[2] = bytes[offset + 1];
        value[3] = bytes[offset];
        return BitConverter.ToSingle(value, 0);
    }
}
