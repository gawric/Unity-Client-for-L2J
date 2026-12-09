#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Imports the original eight TerrainSector sun-intensity windows as a texture
/// array. The ground and every overlay sample this map's own array at the two
/// global time slots supplied by L2EnvWorldLut; no Unity shadow rebake is used.
/// </summary>
public static class L2SquareTerrainShadows {
    const string TextureProperty = "_L2SquareTerrainIntensity";
    const string OriginProperty = "_L2SquareTerrainIntensityOrigin";

    [Serializable]
    class ShadowFile {
        public int format;
        public string binary;
        public int grid;
        public float cellUu;
        public float[] originUu;
        public int slots;
        public int sectors;
        public int sunSectors;
        public int validCells;
        public int zeroCells;
        public int changingCells;
        public int overlapDisagree;
    }

    public static void Apply(L2SquareContext ctx, string dataFile) {
        ShadowFile file = L2SquareBuilder.Read<ShadowFile>(dataFile);
        if (file == null || file.format != 1 || file.grid < 2 || file.slots != 8
                || file.originUu == null || file.originUu.Length != 2
                || string.IsNullOrEmpty(file.binary)) {
            throw new InvalidOperationException("Invalid terrain shadow metadata: " + dataFile);
        }
        if (file.overlapDisagree != 0) {
            throw new InvalidOperationException(dataFile + " has conflicting sector overlap bytes: "
                    + file.overlapDisagree);
        }

        string directory = Path.GetDirectoryName(L2SquareBuilder.Abs(dataFile));
        string binaryPath = Path.Combine(directory, file.binary);
        if (!File.Exists(binaryPath)) {
            throw new FileNotFoundException("Original terrain sun masks are missing", binaryPath);
        }

        int plane = checked(file.grid * file.grid);
        var rgba = new byte[plane * 4];
        Texture2DArray texture = LoadOrCreateTexture(ctx.Dir + "/TerrainShadows.asset", file.grid, file.slots);
        using (var reader = new BinaryReader(File.OpenRead(binaryPath))) {
            string magic = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
            int version = reader.ReadInt32();
            int grid = reader.ReadInt32();
            int slots = reader.ReadInt32();
            if (magic != "L2IG" || version != 2 || grid != file.grid || slots != file.slots) {
                throw new InvalidOperationException("Unexpected L2IG header: " + binaryPath);
            }
            for (int slot = 0; slot < file.slots; slot++) {
                float hours = reader.ReadSingle();
                float expectedHours = 24f * (slot + 0.5f) / file.slots;
                if (Mathf.Abs(hours - expectedHours) > 0.001f) {
                    throw new InvalidOperationException(binaryPath + " slot " + slot
                            + " hours=" + hours + ", expected=" + expectedHours);
                }
                byte[] intensity = reader.ReadBytes(plane);
                byte[] valid = reader.ReadBytes(plane);
                if (intensity.Length != plane || valid.Length != plane) {
                    throw new EndOfStreamException("Truncated L2IG slot " + slot + ": " + binaryPath);
                }
                for (int cell = 0; cell < plane; cell++) {
                    rgba[cell * 4] = intensity[cell];
                    rgba[cell * 4 + 1] = valid[cell];
                    rgba[cell * 4 + 2] = 0;
                    rgba[cell * 4 + 3] = 255;
                }
                texture.SetPixelData(rgba, 0, slot);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) {
                throw new InvalidOperationException("Unexpected trailing L2IG bytes: " + binaryPath);
            }
        }
        texture.Apply(false, false);
        EditorUtility.SetDirty(texture);

        GameObject ground = null;
        foreach (GameObject root in ctx.Scene.GetRootGameObjects()) {
            if (root.name == "Ground") {
                ground = root;
                break;
            }
        }
        if (ground == null) {
            throw new InvalidOperationException("Ground is missing; terrainShadows must follow terrainLayers");
        }
        var materials = new HashSet<Material>();
        var origin = new Vector4(file.originUu[0], file.originUu[1], file.cellUu, file.grid);
        foreach (MeshRenderer renderer in ground.GetComponentsInChildren<MeshRenderer>(true)) {
            Material material = renderer.sharedMaterial;
            if (material == null || !materials.Add(material)) {
                continue;
            }
            if (!material.HasProperty(TextureProperty) || !material.HasProperty(OriginProperty)) {
                throw new InvalidOperationException(material.name + " does not support square terrain shadows");
            }
            material.SetTexture(TextureProperty, texture);
            material.SetVector(OriginProperty, origin);
            EditorUtility.SetDirty(material);
        }
        if (materials.Count == 0) {
            throw new InvalidOperationException("No terrain materials received the original sun masks");
        }
        Debug.Log("Terrain shadows slots=" + file.slots + " grid=" + file.grid
                + " sectors=" + file.sunSectors + "/" + file.sectors
                + " valid=" + file.validCells + " zero=" + file.zeroCells
                + " changing=" + file.changingCells + " materials=" + materials.Count
                + " originUE=" + file.originUu[0] + "," + file.originUu[1]);
    }

    static Texture2DArray LoadOrCreateTexture(string path, int grid, int slots) {
        Texture2DArray texture = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        if (texture != null && (texture.width != grid || texture.height != grid || texture.depth != slots)) {
            AssetDatabase.DeleteAsset(path);
            texture = null;
        }
        if (texture == null) {
            texture = new Texture2DArray(grid, grid, slots, TextureFormat.RGBA32, false, true);
            texture.name = "TerrainShadows";
            AssetDatabase.CreateAsset(texture, path);
        }
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        return texture;
    }
}
#endif
