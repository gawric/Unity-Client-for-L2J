#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds a persistent Texture2DArray for an exported StaticMesh AnimNext chain.
/// Frame references are resolved exactly; incomplete chains never degrade silently
/// to a static material. Playback is discrete and owned by the water shader.
/// </summary>
public static class L2SquareTextureAnimation
{
    sealed class FramePixels
    {
        public string Reference;
        public int Width;
        public int Height;
        public bool Srgb;
        public FilterMode Filter;
        public TextureWrapMode WrapU;
        public TextureWrapMode WrapV;
        public int AnisoLevel;
        public Color32[] Pixels;
    }

    public static void Configure(
        Material material,
        L2StaticTextureAnimation animation,
        string context,
        Func<string, Texture2D> resolver)
    {
        if (material == null)
            throw new ArgumentNullException(nameof(material));
        if (resolver == null)
            throw new ArgumentNullException(nameof(resolver));

        Clear(material);
        if (animation == null)
            return;
        if (!material.HasProperty("_AnimNextFrames"))
            throw new InvalidOperationException(context + ": shader does not support AnimNext");
        if (animation.Frames == null || animation.Frames.Count < 2)
            throw new InvalidOperationException(context + ": AnimNext has fewer than two resolved frames");

        float frameRate = ResolveRate(animation, context);
        if (animation.TotalFrameNum != animation.Frames.Count)
        {
            Warn(context, "TotalFrameNum=" + animation.TotalFrameNum +
                " differs from resolved frames=" + animation.Frames.Count +
                "; using the resolved root-first chain");
        }
        if (animation.PrimeCount != 0)
        {
            Warn(context, "PrimeCount=" + animation.PrimeCount +
                " is not applied; using root-first playback");
        }

        var frames = new List<FramePixels>(animation.Frames.Count);
        for (int i = 0; i < animation.Frames.Count; i++)
        {
            FramePixels frame = ReadFrame(animation.Frames[i], context, resolver);
            if (frames.Count > 0)
            {
                FramePixels first = frames[0];
                if (frame.Width != first.Width || frame.Height != first.Height)
                {
                    throw new InvalidOperationException(context + ": AnimNext frame dimensions differ: " +
                        first.Reference + "=" + first.Width + "x" + first.Height + ", " +
                        frame.Reference + "=" + frame.Width + "x" + frame.Height);
                }
                if (frame.Srgb != first.Srgb)
                {
                    Debug.Log("L2_ANIMNEXT " + context + ": importer sRGB differs for " +
                        frame.Reference + "; array uses root sRGB=" + first.Srgb +
                        ", source importers unchanged");
                }
            }
            frames.Add(frame);
        }

        Texture2DArray array = BuildArray(material, frames);
        material.SetTexture("_AnimNextFrames", array);
        material.SetFloat("_AnimNextFrameCount", frames.Count);
        material.SetFloat("_AnimNextFrameRate", frameRate);
        material.SetFloat("_AnimNextOneTime", animation.OneTimeAnimLoop ? 1f : 0f);
        EditorUtility.SetDirty(array);
        EditorUtility.SetDirty(material);

        Debug.Log("L2_ANIMNEXT " + context +
            " root=" + animation.RootTextureReference +
            " frames=" + frames.Count +
            " rate=" + frameRate.ToString("0.###", CultureInfo.InvariantCulture) +
            " oneTime=" + animation.OneTimeAnimLoop +
            " array=" + AssetDatabase.GetAssetPath(array));
    }

    static float ResolveRate(L2StaticTextureAnimation animation, string context)
    {
        float min = animation.MinFrameRate;
        float max = animation.MaxFrameRate;
        if (float.IsNaN(min) || float.IsInfinity(min) ||
            float.IsNaN(max) || float.IsInfinity(max) || max <= 0f)
        {
            throw new InvalidOperationException(context +
                ": AnimNext MaxFrameRate must be finite and positive, actual=" + max);
        }
        if (Math.Abs(min - max) > 1e-5f)
        {
            Warn(context, "MinFrameRate=" + min + " differs from MaxFrameRate=" + max +
                "; native randomized timing is not reproduced, using MaxFrameRate=" + max);
        }
        return max;
    }

    static FramePixels ReadFrame(
        string reference, string context, Func<string, Texture2D> resolver)
    {
        int separator = string.IsNullOrEmpty(reference) ? -1 : reference.LastIndexOf('.');
        if (separator <= 0 || separator >= reference.Length - 1)
            throw new InvalidOperationException(context + ": invalid AnimNext frame reference '" + reference + "'");
        string objectName = reference.Substring(separator + 1);

        Texture2D texture = resolver(reference);
        if (texture == null || !string.Equals(texture.name, objectName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(context +
                ": AnimNext frame was not resolved exactly: " + reference);
        }

        string path = AssetDatabase.GetAssetPath(texture);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            throw new InvalidOperationException(context + ": AnimNext frame has no TextureImporter: " + path);

        bool wasReadable = importer.isReadable;
        try
        {
            if (!wasReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            Texture2D readable = AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? texture;
            var result = new FramePixels
            {
                Reference = reference,
                Width = readable.width,
                Height = readable.height,
                Srgb = importer.sRGBTexture,
                Filter = readable.filterMode,
                WrapU = readable.wrapModeU,
                WrapV = readable.wrapModeV,
                AnisoLevel = readable.anisoLevel,
                Pixels = readable.GetPixels32(0)
            };
            if (result.Pixels == null || result.Pixels.Length != result.Width * result.Height)
            {
                throw new InvalidOperationException(context +
                    ": unexpected AnimNext pixel count for " + reference);
            }
            return result;
        }
        catch (Exception ex) when (!(ex is InvalidOperationException))
        {
            throw new InvalidOperationException(context + ": cannot read AnimNext frame " + reference, ex);
        }
        finally
        {
            if (!wasReadable)
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }
    }

    static Texture2DArray BuildArray(Material material, List<FramePixels> frames)
    {
        FramePixels first = frames[0];
        string materialPath = AssetDatabase.GetAssetPath(material);
        string arrayName = material.name + "_AnimNextFrames";
        if (!string.IsNullOrEmpty(materialPath))
        {
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(materialPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Texture2DArray old && old.name == arrayName)
                    UnityEngine.Object.DestroyImmediate(old, true);
            }
        }

        var array = new Texture2DArray(
            first.Width, first.Height, frames.Count, TextureFormat.RGBA32,
            mipChain: true, linear: !first.Srgb)
        {
            name = arrayName,
            filterMode = first.Filter,
            wrapModeU = first.WrapU,
            wrapModeV = first.WrapV,
            anisoLevel = first.AnisoLevel
        };
        if (!string.IsNullOrEmpty(materialPath))
        {
            array.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(array, material);
        }

        for (int i = 0; i < frames.Count; i++)
            array.SetPixels32(frames[i].Pixels, i, 0);
        array.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        return array;
    }

    static void Clear(Material material)
    {
        if (material.HasProperty("_AnimNextFrames"))
            material.SetTexture("_AnimNextFrames", null);
        if (material.HasProperty("_AnimNextFrameCount"))
            material.SetFloat("_AnimNextFrameCount", 0f);
        if (material.HasProperty("_AnimNextFrameRate"))
            material.SetFloat("_AnimNextFrameRate", 0f);
        if (material.HasProperty("_AnimNextOneTime"))
            material.SetFloat("_AnimNextOneTime", 0f);
    }

    static void Warn(string context, string message)
    {
        Debug.LogWarning("L2_ANIMNEXT_WARNING " + context + ": " + message);
    }
}
#endif
