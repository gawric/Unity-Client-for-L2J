#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds a persistent Texture2DArray for one exported UTexture.AnimNext chain.
/// The shader owns playback; particle spawn, movement and lifetime stay unchanged.
/// </summary>
public static class L2EffectTextureAnimation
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
        UcEmitterDefinition emitter,
        int meshSlotIndex,
        string effectClassName)
    {
        if (material == null)
            return;

        Clear(material);
        if (emitter == null)
            return;

        UcTextureAnimation animation = FindSlot(emitter.TextureAnimations, meshSlotIndex);
        if (animation == null)
            return;

        string context = (string.IsNullOrWhiteSpace(effectClassName) ? "map" : effectClassName) +
            "/" + emitter.EmitterName + " Materials[" + meshSlotIndex + "]";
        if (!material.HasProperty("_AnimNextFrames"))
        {
            Warn(context, "the emitter shader does not support AnimNext; keeping _MainTex");
            return;
        }
        if (animation.Frames == null || animation.Frames.Count < 2)
        {
            Warn(context, "fewer than two resolved frames; keeping _MainTex");
            return;
        }

        if (!TryResolveRate(animation, context, out float frameRate))
            return;
        if (animation.TotalFrameNum != animation.Frames.Count)
        {
            Warn(context, "TotalFrameNum=" + animation.TotalFrameNum +
                " differs from resolved frames=" + animation.Frames.Count +
                "; using the resolved root-first chain");
        }
        if (animation.PrimeCount != 0)
        {
            // PrimeCount is retained in JSON but its native warmup contract is not
            // implemented. Do not silently skip frames to make it look primed.
            Warn(context, "PrimeCount=" + animation.PrimeCount +
                " is not applied; using root-first playback");
        }

        var frames = new List<FramePixels>(animation.Frames.Count);
        for (int i = 0; i < animation.Frames.Count; i++)
        {
            FramePixels frame = ReadFrame(animation.Frames[i], context);
            if (frame == null)
                return;

            if (frames.Count > 0)
            {
                FramePixels first = frames[0];
                if (frame.Width != first.Width || frame.Height != first.Height)
                {
                    Warn(context, "frame dimensions differ: " + first.Reference + "=" +
                        first.Width + "x" + first.Height + ", " + frame.Reference + "=" +
                        frame.Width + "x" + frame.Height +
                        "; no resize was invented, keeping _MainTex");
                    return;
                }
                if (frame.Srgb != first.Srgb)
                {
                    // sRGB is a sampling flag, not a reason to rewrite shared PNGs.
                    // Preserve the established root appearance in the dedicated array.
                    Debug.Log("[L2EffectGenerator] AnimNext " + context +
                        ": importer sRGB differs for " + frame.Reference +
                        "; array uses root sRGB=" + first.Srgb +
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

        Debug.Log("[L2EffectGenerator] AnimNext " + context +
            " root=" + animation.RootTextureReference +
            " frames=" + frames.Count +
            " rate=" + frameRate.ToString("0.###", CultureInfo.InvariantCulture) +
            " oneTime=" + animation.OneTimeAnimLoop +
            " array=" + AssetDatabase.GetAssetPath(array));
    }

    static UcTextureAnimation FindSlot(List<UcTextureAnimation> animations, int slot)
    {
        if (animations == null)
            return null;
        for (int i = 0; i < animations.Count; i++)
        {
            UcTextureAnimation animation = animations[i];
            if (animation != null && animation.SlotIndex == slot)
                return animation;
        }
        return null;
    }

    static bool TryResolveRate(UcTextureAnimation animation, string context, out float rate)
    {
        float min = animation.MinFrameRate;
        float max = animation.MaxFrameRate;
        rate = 0f;
        if (float.IsNaN(min) || float.IsInfinity(min) ||
            float.IsNaN(max) || float.IsInfinity(max))
        {
            Warn(context, "non-finite frame rate; keeping _MainTex");
            return false;
        }
        if (Math.Abs(min - max) > 1e-5f)
        {
            // Native randomized timing has not been established. A constant minimum
            // rate is an explicit fallback, never represented as exact UE parity.
            rate = min > 0f ? min : max;
            Warn(context, "MinFrameRate=" + min + " differs from MaxFrameRate=" + max +
                "; randomized native timing is unsupported, using constant fallback rate=" + rate);
        }
        else
        {
            rate = min;
        }
        if (rate <= 0f)
        {
            Warn(context, "frame rate is not positive; keeping _MainTex");
            return false;
        }
        return true;
    }

    static FramePixels ReadFrame(string reference, string context)
    {
        if (!L2EffectImportUtil.TryParseRef(reference, out _, out string objectName))
        {
            Warn(context, "invalid frame reference '" + reference + "'; keeping _MainTex");
            return null;
        }

        Texture2D texture = L2EffectTextureResolver.FindByUcName(objectName);
        if (texture != null &&
            !string.Equals(texture.name, objectName, StringComparison.OrdinalIgnoreCase))
        {
            // Resolver has a fuzzy fallback for legacy hand-authored skills. It is
            // not safe for a frame chain: import the requested full reference instead.
            texture = null;
        }
        texture ??= L2EffectGeneratorViewerImport.TryImportTexture(reference);
        if (texture == null ||
            !string.Equals(texture.name, objectName, StringComparison.OrdinalIgnoreCase))
        {
            Warn(context, "frame was not resolved exactly: " + reference +
                "; keeping _MainTex");
            return null;
        }

        string path = AssetDatabase.GetAssetPath(texture);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Warn(context, "frame has no TextureImporter: " + path + "; keeping _MainTex");
            return null;
        }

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
                Warn(context, "unexpected pixel count for " + reference + "; keeping _MainTex");
                return null;
            }
            return result;
        }
        catch (Exception ex)
        {
            Warn(context, "cannot read " + reference + ": " + ex.Message + "; keeping _MainTex");
            return null;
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
        // Apply(makeNoLongerReadable:true) is intentional for runtime memory.
        // Recreate our subasset on each editor build instead of writing into a
        // non-readable array left by the previous generation.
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
