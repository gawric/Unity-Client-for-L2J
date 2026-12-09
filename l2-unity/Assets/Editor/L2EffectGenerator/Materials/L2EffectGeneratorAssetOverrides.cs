#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Corrections for decompiler mistakes in .uc / FBX materials, and
/// projectile-basis mapping that UC cannot express.
/// </summary>
public static class L2EffectGeneratorAssetOverrides
{
    const float ActorXEpsilon = 1e-8f;

    public static bool IsWeaponChargeBooksClass(string className)
    {
        if (string.IsNullOrEmpty(className) ||
            className.Length != 8 ||
            !className.StartsWith("e_u", StringComparison.OrdinalIgnoreCase) ||
            !className.EndsWith("_b", StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(className.Substring(3, 3), out int effectNumber))
        {
            return false;
        }

        // weapon_shot.int OnBooks / SpiritOnBooks classes.
        return (effectNumber >= 505 && effectNumber <= 510) ||
               (effectNumber >= 512 && effectNumber <= 517);
    }

    /// <summary>
    /// fx_m_t0089 stores the smoke silhouette in alpha, but its fully transparent
    /// texels still have RGB around 100/255. PTDS_Translucent is One+One and does
    /// not use output alpha, so that RGB otherwise draws the whole quad as a pale
    /// square. Fold only this texture's source alpha into RGB; keep its authored
    /// 2x2 atlas, random-cell range and One+One render state unchanged.
    /// </summary>
    public static bool NeedsAdditiveTextureAlphaMask(UcEmitterDefinition emitter)
    {
        return emitter != null &&
               emitter.TextureUSubdivisions == 2 &&
               emitter.TextureVSubdivisions == 2 &&
               string.Equals(emitter.DrawStyle, "PTDS_Translucent", StringComparison.OrdinalIgnoreCase) &&
               string.Equals(
                   GetUcObjectName(emitter.TextureReference),
                   "fx_m_t0089",
                   StringComparison.OrdinalIgnoreCase);
    }

    // Per-slot MainTex names. One entry is applied to every slot; several
    // entries map 1:1 onto MeshEmitter materials (duplicates are kept).
    static readonly Dictionary<string, string[]> StaticMeshToTextures =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "windblowin00", new[] { "fx_m_t0001" } },
            { "windblowin01", new[] { "fx_m_t0001" } },
            { "black_vampire01", new[] { "fx_m_t0032", "fx_m_t0032", "fx_m_t0009" } },
            { "sh2", new[] { "FX_M_T8030" } },
        };

    // Slot 2 diamond: live TFactor + floor/contrast from RenderDoc
    // (vampiric_deprecate MeshEmitter34_2). Cull Off = diamond winding.
    static readonly Dictionary<string, MeshSlotShadingOverride> StaticMeshSlotShading =
        new Dictionary<string, MeshSlotShadingOverride>(StringComparer.OrdinalIgnoreCase)
        {
            {
                "black_vampire01/2",
                new MeshSlotShadingOverride(
                    false,
                    true,
                    new Color(0.295f, 0.039f, 0.070f, 1f),
                    0.18f,
                    0.72f)
            },
        };

    // Opt-out if a projectile emitter must keep raw UC X.
    static readonly HashSet<string> SkipAlignActorXWithProjectileFlight =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Per-effect draw order. Lower queue draws first (behind).
    /// bl_body_to_mind_ca: Mesh3 < DarkMatter < circle/aura/sprites.
    /// </summary>
    static readonly Dictionary<string, DrawOrderOverride> EmitterDrawOrder =
        new Dictionary<string, DrawOrderOverride>(StringComparer.OrdinalIgnoreCase)
        {
            { "bl_body_to_mind_ca/MeshEmitter3", new DrawOrderOverride(2998, -1) },
            { "bl_body_to_mind_ca/MeshEmitter0", new DrawOrderOverride(2999, 0) },
            { "bl_body_to_mind_ca/MeshEmitter1", new DrawOrderOverride(3000, 1) },
            { "bl_body_to_mind_ca/MeshEmitter2", new DrawOrderOverride(3000, 1) },
            { "bl_body_to_mind_ca/SpriteEmitter4", new DrawOrderOverride(3000, 1) },
        };

    // UC StartLocationOffset Z=-14 is a mesh-local drop (~27cm). Spawn is already
    // TargetOverHead (nameplate); keeping the dump puts VampireEye in the ground.
    static readonly Dictionary<string, Vector3> EmitterStartLocationOffset =
        new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase)
        {
            { "m_u003_c/MeshEmitter34", Vector3.zero },
        };

    // Dump lists VampireBlink (SpriteEmitter10) on the trailer; live shot is
    // eye + flash only. The blink already flies on m_u003_b.
    static readonly HashSet<string> SkipEmitters =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "m_u003_c/SpriteEmitter10",
        };

    const string FxMt0005Cell6IsWrongAtlas = "fx_m_t0005";
    const int FxMt0005DumpedSubdivisionStart = 6;
    const int FxMt0005DumpedSubdivisionEnd = 8;
    const int FxMt0005CorrectSubdivisionStart = 7;
    const int FxMt0005CorrectSubdivisionEnd = 8;

    const string FxMt0005Atlas = "fx_m_t0005";
    const string FxMt0005Uv2CellTexture = "fx_m_t0005_A";
    const int FxMt0005Uv2 = 2;
    const int FxMt0005Uv2DumpedEnd = 3;
    const int FxMt0005Uv2Cell = 2;
    const float FxMt0005Uv2CellRgbBoost = 2f;

    const string FxMt0067Atlas = "fx_m_t0067";
    const int FxMt0067USub = 2;
    const int FxMt0067VSub = 4;
    const int FxMt0067DumpedStart = 2;
    const int FxMt0067DumpedEnd = 4;
    const int FxMt0067CorrectEnd = 3;

    const string FxMt0006Atlas = "fx_m_t0006";
    const string FxMt0006LinearAtlas = "fx_m_t0006_sRGB_Disabled";
    const int FxMt0006USub = 4;
    const int FxMt0006VSub = 2;
    const int FxMt0006DumpedEnd = 5;
    const int FxMt0006Cell = 4;

    const string FxMt8146Atlas = "fx_m_t8146";
    const float FxMt8146DarkenRgbBoost = 5f;
    const float FxMt8146DarkenOpacity = 1f;
    const string FxMt8138Atlas = "fx_m_t8138";
    const float FxMt8138BrightenRgbBoost = 2f;

    const string CrossPoisonMesh = "cross_poison";
    const string FxMt8115Atlas = "fx_m_t8115";
    const float FxMt8115CrossPoisonRgbBoost = 2f;

    const string FxEFireLight02 = "FX_E_fire_light02";
    const float FxEFireLight02RgbBoost = 2f;

    const string FxMt3037Atlas = "fx_m_t_3037";
    const float FxMt3037RgbBoost = 2f;

    const string FxMt1003Atlas = "fx_m_t1003";
    const float FxMt1003RgbBoost = 2f;

    const string GuardnaiaCenterMesh = "guardnaiaCenter";
    const string FxMt8034Atlas = "fx_m_t8034";
    const float FxMt8034GuardnaiaRgbBoost = 2f;

    const string SpriteEmitter33Name = "SpriteEmitter33";
    const string SpriteEmitter33Alias = "smorke";
    const string FxMt1018Atlas = "fx_m_t1018";

    const string DMonFire2CaEffect = "d_mon_fire2_ca";
    const string DMonFireTaEffect = "d_mon_fire_ta";
    const string SpriteEmitter30Name = "SpriteEmitter30";
    const string SpriteEmitter30Alias = "Aura";
    const string FxMt4009Atlas = "fx_m_t4009";

    // HE-tuned Opacity for u_npc_id_buff Brighten slots (not raw UC).
    // 2911: UC 0.35 → 1 + ignore tex A (pixel history: ColorScale*tex, A=1).
    // 2398: UC 0.3 → 0.5 (aura_cy / fx_m_t8279).
    // 2399: UC 0.06 → 0.09 + ignore tex A (auracharge01 / fx_m_t0069 BC1).
    const string UNpcIdBuffEffect = "u_npc_id_buff";
    const string SpriteEmitter2911Name = "SpriteEmitter2911";
    const string AuraWooh02Atlas = "aura_wooh02";
    const float SpriteEmitter2911Opacity = 1f;
    const string MeshEmitter2398Name = "MeshEmitter2398";
    const string AuraCyMesh = "aura_cy";
    const string FxMt8279Atlas = "fx_m_t8279";
    const float MeshEmitter2398Opacity = 0.5f;
    const string MeshEmitter2399Name = "MeshEmitter2399";
    const string AuraCharge01Mesh = "auracharge01";
    const string FxMt0069Atlas = "fx_m_t0069";
    const float MeshEmitter2399Opacity = 0.09f;

    /// <summary>
    /// Live High Elf: d_mon_fire2_ca linear UU are baked ×0.583
    /// (StartSize 15→8.746). d_mon_fire_ta stays raw Interlude UC.
    /// Keep Interlude K World 1.1; this scale is applied to UU first.
    /// </summary>
    public const float HighElfUnitScale = 0.58308f;

    const string FxMt0000Atlas = "fx_m_t0000";
    const int FxMt0000Uv = 4;
    const int FxMt0000GlowDumpedStart = 7;
    const int FxMt0000GlowDumpedEnd = 8;
    const int FxMt0000GlowCell = 7;
    const int FxMt0000DumpedStart = 14;
    const int FxMt0000DumpedEnd = 16;
    const int FxMt0000Cell = 15;

    const string FxMt0054Atlas = "fx_m_t0054";
    const string FxMt0054CellTexture = "fx_m_t0054_A";
    const int FxMt0054Uv = 4;
    const int FxMt0054DumpedEnd = 3;
    const int FxMt0054Cell = 2;
    const float FxMt0054RgbBoost = 0.44f;
    const float FxMt0054WorldCalibration = 0.9f;

    public readonly struct MeshSlotShadingOverride
    {
        public readonly bool IgnoreMainTexAlpha;
        public readonly bool CullOff;
        public readonly bool HasTexturePaint;
        public readonly Color TextureFactor;
        public readonly float TextureContrast;
        public readonly float TextureFloor;

        public MeshSlotShadingOverride(bool ignoreMainTexAlpha, bool cullOff)
            : this(ignoreMainTexAlpha, cullOff, Color.white, 1f, 0f, false)
        {
        }

        public MeshSlotShadingOverride(
            bool ignoreMainTexAlpha,
            bool cullOff,
            Color textureFactor,
            float textureContrast,
            float textureFloor)
            : this(ignoreMainTexAlpha, cullOff, textureFactor, textureContrast, textureFloor, true)
        {
        }

        MeshSlotShadingOverride(
            bool ignoreMainTexAlpha,
            bool cullOff,
            Color textureFactor,
            float textureContrast,
            float textureFloor,
            bool hasTexturePaint)
        {
            IgnoreMainTexAlpha = ignoreMainTexAlpha;
            CullOff = cullOff;
            TextureFactor = textureFactor;
            TextureContrast = textureContrast;
            TextureFloor = textureFloor;
            HasTexturePaint = hasTexturePaint;
        }
    }

    public readonly struct DrawOrderOverride
    {
        public readonly int RenderQueue;
        public readonly int SortingOrder;

        public DrawOrderOverride(int renderQueue, int sortingOrder)
        {
            RenderQueue = renderQueue;
            SortingOrder = sortingOrder;
        }
    }

    public static bool TryGetDrawOrder(
        string effectClassName,
        UcEmitterDefinition emitter,
        out DrawOrderOverride drawOrder)
    {
        drawOrder = default;
        if (emitter == null)
        {
            return false;
        }

        string effect = (effectClassName ?? string.Empty).Trim();
        string emitterName = (emitter.EmitterName ?? string.Empty).Trim();
        if (effect.Length == 0 || emitterName.Length == 0)
        {
            return false;
        }

        return EmitterDrawOrder.TryGetValue(effect + "/" + emitterName, out drawOrder);
    }

    public static bool TryGetStartLocationOffset(
        string effectClassName,
        UcEmitterDefinition emitter,
        out Vector3 offset)
    {
        offset = Vector3.zero;
        if (emitter == null)
        {
            return false;
        }

        string effect = (effectClassName ?? string.Empty).Trim();
        string emitterName = (emitter.EmitterName ?? string.Empty).Trim();
        if (effect.Length == 0 || emitterName.Length == 0)
        {
            return false;
        }

        return EmitterStartLocationOffset.TryGetValue(effect + "/" + emitterName, out offset);
    }

    public static bool ShouldSkipEmitter(string effectClassName, string emitterName)
    {
        if (string.IsNullOrWhiteSpace(effectClassName) ||
            string.IsNullOrWhiteSpace(emitterName))
        {
            return false;
        }

        return SkipEmitters.Contains(effectClassName.Trim() + "/" + emitterName.Trim());
    }

    public static bool TryGetTextureForStaticMesh(string staticMeshReference, out string textureName)
    {
        textureName = null;
        if (!TryGetTexturesForStaticMesh(staticMeshReference, out string[] names) ||
            names == null ||
            names.Length == 0)
        {
            return false;
        }

        textureName = names[0];
        return !string.IsNullOrWhiteSpace(textureName);
    }

    public static bool TryGetTexturesForStaticMesh(string staticMeshReference, out string[] textureNames)
    {
        textureNames = null;
        string meshName = GetUcObjectName(staticMeshReference);
        if (string.IsNullOrWhiteSpace(meshName))
        {
            return false;
        }

        return StaticMeshToTextures.TryGetValue(meshName, out textureNames);
    }

    public static bool TryGetMeshSlotShading(
        string staticMeshReference,
        int slotIndex,
        out MeshSlotShadingOverride shading)
    {
        shading = default;
        string meshName = GetUcObjectName(staticMeshReference);
        if (string.IsNullOrWhiteSpace(meshName) || slotIndex < 0)
        {
            return false;
        }

        return StaticMeshSlotShading.TryGetValue(meshName + "/" + slotIndex, out shading);
    }

    /// <summary>
    /// fx_m_t0005 4x4: UC often dumps SubdivisionStart=6 End=8, but cell 6
    /// is a different atlas tile. Keep only 7..8 when that exact dump matches.
    /// </summary>
    public static bool TryCorrectFxMt0005Subdivision68(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (emitter == null ||
            start != FxMt0005DumpedSubdivisionStart ||
            end != FxMt0005DumpedSubdivisionEnd)
        {
            return false;
        }

        string textureName = GetUcObjectName(emitter.TextureReference);
        if (!string.Equals(textureName, FxMt0005Cell6IsWrongAtlas, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        start = FxMt0005CorrectSubdivisionStart;
        end = FxMt0005CorrectSubdivisionEnd;
        return true;
    }

    /// <summary>
    /// 2x2 atlas, Texture=fx_m_t0005, cells 2..3 or 2..2: bind fx_m_t0005_A
    /// (not the sRGB dump) and Boost 2. Adjacent-pair collapse would turn
    /// 2..3 into cell 3 (wrong tile); pin both indices to cell 2.
    /// </summary>
    public static bool TryGetFxMt0005Uv2Cell23(
        UcEmitterDefinition emitter,
        out string textureName,
        out float rgbBoost)
    {
        textureName = null;
        rgbBoost = 1f;
        if (!IsFxMt0005Uv2Cell2Dump(emitter))
        {
            return false;
        }

        textureName = FxMt0005Uv2CellTexture;
        rgbBoost = FxMt0005Uv2CellRgbBoost;
        return true;
    }

    public static bool TryCorrectFxMt0005Uv2Cell2(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (!IsFxMt0005Uv2Cell2Dump(emitter))
        {
            return false;
        }

        start = FxMt0005Uv2Cell;
        end = FxMt0005Uv2Cell;
        return true;
    }

    /// <summary>
    /// 4x4 atlas, Texture=fx_m_t0054, cells 2..3 or 2..2: bind fx_m_t0054_A,
    /// keep Start=2 End=3, sample static cell 2. World K 0.9 and Boost 0.44
    /// compensate Unity Linear AlphaBlend vs L2 UNORM (size + milk).
    /// Adjacent-pair collapse would turn 2..3 into timed cell 3.
    /// </summary>
    public static bool TryGetFxMt0054Uv44Cell2(
        UcEmitterDefinition emitter,
        out string textureName,
        out float rgbBoost,
        out float worldCalibration)
    {
        textureName = null;
        rgbBoost = 1f;
        worldCalibration = 0f;
        if (!IsFxMt0054Uv44Cell2Dump(emitter))
        {
            return false;
        }

        textureName = FxMt0054CellTexture;
        rgbBoost = FxMt0054RgbBoost;
        worldCalibration = FxMt0054WorldCalibration;
        return true;
    }

    public static bool TryCorrectFxMt0054Uv44Cell2(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (!IsFxMt0054Uv44Cell2Dump(emitter))
        {
            return false;
        }

        start = FxMt0054Cell;
        end = FxMt0054DumpedEnd;
        return true;
    }

    /// <summary>
    /// fx_m_t0069 uses the Korean 2x4 column-major atlas. For this exact
    /// authored range, High Elf uses cells 5..6 rather than the dumped 5..7.
    /// Narrow only the random range; never change the atlas or its UV mapping.
    /// </summary>
    public static bool TryCorrectFxMt0069Subdivision57(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (emitter == null ||
            emitter.SubdivisionStart != 5 ||
            emitter.SubdivisionEnd != 7 ||
            !string.Equals(
                GetUcObjectName(emitter.TextureReference),
                FxMt0069Atlas,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        start = 5;
        end = 6;
        return true;
    }

    /// <summary>
    /// fx_m_t0067 2x4 with UseRandomSubdivision and cells 2..4 is a bad dump.
    /// Keep the 2x4 atlas and random cells 2..3, matching SpriteEmitter325.
    /// StaticSubdivision remains serialized as 0 but is ignored in Random mode;
    /// Static mode would incorrectly select the large white orb in cell 0.
    /// </summary>
    public static bool TryCorrectFxMt0067Uv24Random(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (!IsFxMt0067Uv24RandomDump(emitter))
        {
            return false;
        }

        start = FxMt0067DumpedStart;
        end = FxMt0067CorrectEnd;
        return true;
    }

    public static bool IsFxMt0067Uv24RandomDump(UcEmitterDefinition emitter)
    {
        if (emitter == null ||
            !emitter.UseRandomSubdivision ||
            emitter.TextureUSubdivisions != FxMt0067USub ||
            emitter.TextureVSubdivisions != FxMt0067VSub ||
            emitter.SubdivisionStart != FxMt0067DumpedStart ||
            emitter.SubdivisionEnd != FxMt0067DumpedEnd)
        {
            return false;
        }

        return string.Equals(
            GetUcObjectName(emitter.TextureReference),
            FxMt0067Atlas,
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 4x2 atlas, Texture=fx_m_t0006, cells 4..5 or 4..4: pin both to cell 4.
    /// Adjacent-pair collapse would pick cell 5 (wrong tile).
    /// </summary>
    public static bool TryCorrectFxMt0006Uv42Cell4(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (!IsFxMt0006Uv42Cell4Dump(emitter))
        {
            return false;
        }

        start = FxMt0006Cell;
        end = FxMt0006Cell;
        return true;
    }

    /// <summary>
    /// Same dump as cell-4 pin: bind the linear atlas, not sRGB fx_m_t0006,
    /// and enable Color Gamma To Linear.
    /// </summary>
    public static bool TryGetFxMt0006Uv42LinearTexture(
        UcEmitterDefinition emitter,
        out string textureName,
        out float rgbBoost,
        out bool colorGammaToLinear)
    {
        textureName = null;
        rgbBoost = 1f;
        colorGammaToLinear = false;
        if (!IsFxMt0006Uv42Cell4Dump(emitter))
        {
            return false;
        }

        textureName = FxMt0006LinearAtlas;
        colorGammaToLinear = true;
        return true;
    }

    static bool IsFxMt0006Uv42Cell4Dump(UcEmitterDefinition emitter)
    {
        if (emitter == null ||
            emitter.TextureUSubdivisions != FxMt0006USub ||
            emitter.TextureVSubdivisions != FxMt0006VSub)
        {
            return false;
        }

        bool isDumpedPair =
            emitter.SubdivisionStart == FxMt0006Cell &&
            emitter.SubdivisionEnd == FxMt0006DumpedEnd;
        bool isPinnedCell =
            emitter.SubdivisionStart == FxMt0006Cell &&
            emitter.SubdivisionEnd == FxMt0006Cell;
        if (!isDumpedPair && !isPinnedCell)
        {
            return false;
        }

        return string.Equals(
            GetUcObjectName(emitter.TextureReference),
            FxMt0006Atlas,
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Darken smoke (d_mon_fire_ta SpriteEmitter1482): UC Texture=fx_m_t8146
    /// + PTDS_Darken. Linear atlas + Boost 5 + Opacity 1 restore the shadow.
    /// </summary>
    public static bool TryGetFxMt8146PtdsDarken(
        UcEmitterDefinition emitter,
        out float rgbBoost,
        out float opacity)
    {
        rgbBoost = 1f;
        opacity = 0f;
        if (emitter == null ||
            !string.Equals(emitter.DrawStyle, "PTDS_Darken", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(
                GetUcObjectName(emitter.TextureReference),
                FxMt8146Atlas,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt8146DarkenRgbBoost;
        opacity = FxMt8146DarkenOpacity;
        return true;
    }

    /// <summary>
    /// Brighten center (d_mon_fire_ta SpriteEmitter1487): UC Texture=fx_m_t8138
    /// + PTDS_Brighten. Linear atlas + Boost 2. D3D9 is tex * vertexColor.
    /// </summary>
    public static bool TryGetFxMt8138PtdsBrighten(
        UcEmitterDefinition emitter,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        if (emitter == null ||
            !string.Equals(emitter.DrawStyle, "PTDS_Brighten", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(
                GetUcObjectName(emitter.TextureReference),
                FxMt8138Atlas,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt8138BrightenRgbBoost;
        return true;
    }

    /// <summary>
    /// MeshEmitter833 / cross_poison: dump binds Texture=fx_m_t8115.
    /// Linear atlas + Color Gamma To Linear + Boost 2.
    /// </summary>
    public static bool TryGetCrossPoisonFxMt8115(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        if (emitter == null ||
            !string.Equals(
                GetUcObjectName(emitter.StaticMeshReference),
                CrossPoisonMesh,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter.TextureReference);
        if (!string.Equals(textureName, FxMt8115Atlas, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt8115CrossPoisonRgbBoost;
        return true;
    }

    /// <summary>
    /// guardnaiaCenter + fx_m_t8034: linear atlas + Color Gamma To Linear + Boost 2.
    /// </summary>
    public static bool TryGetGuardnaiaCenterFxMt8034(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        if (emitter == null ||
            !string.Equals(
                GetUcObjectName(emitter.StaticMeshReference),
                GuardnaiaCenterMesh,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter.TextureReference);
        if (!string.Equals(textureName, FxMt8034Atlas, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt8034GuardnaiaRgbBoost;
        return true;
    }

    /// <summary>
    /// FX_E_fire_light02 (d_mon_fire_ta SpriteEmitter1488): linear atlas +
    /// Color Gamma To Linear + Boost 2.
    /// </summary>
    public static bool TryGetFxEFireLight02(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter != null ? emitter.TextureReference : null);
        if (!string.Equals(textureName, FxEFireLight02, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxEFireLight02RgbBoost;
        return true;
    }

    /// <summary>
    /// fx_m_t_3037 (d_mon_fire2_ca): linear atlas + Color Gamma To Linear + Boost 2.
    /// </summary>
    public static bool TryGetFxMt3037(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter != null ? emitter.TextureReference : null);
        if (!string.Equals(textureName, FxMt3037Atlas, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt3037RgbBoost;
        return true;
    }

    /// <summary>
    /// fx_m_t1003: linear atlas + Boost 2.
    /// </summary>
    public static bool TryGetFxMt1003(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        out float rgbBoost)
    {
        rgbBoost = 1f;
        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter != null ? emitter.TextureReference : null);
        if (!string.Equals(textureName, FxMt1003Atlas, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        rgbBoost = FxMt1003RgbBoost;
        return true;
    }

    /// <summary>
    /// d_mon_fire2_ca SpriteEmitter33 / smorke: fx_m_t1018, PTDU_Forward.
    /// L2 FF is tex * vertexColor, Blend One One. Do not Boost or Gamma→Linear:
    /// dark ColorScale + Opacity 0.3 then pow(rgb,2) crushes the additive smoke.
    /// </summary>
    public static bool TryGetSpriteEmitter33FxMt1018(
        UcEmitterDefinition emitter,
        Texture2D currentTexture)
    {
        if (emitter == null || !IsSpriteEmitter33(emitter))
        {
            return false;
        }

        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter.TextureReference);
        return string.Equals(textureName, FxMt1018Atlas, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGetHighElfSpriteUnitScale(string effectClassName, out float unitScale)
    {
        unitScale = 0f;
        // Live HE: d_mon_fire2_ca bakes UU ×0.583; d_mon_fire_ta stays raw UC (ratio=1).
        if (string.IsNullOrWhiteSpace(effectClassName) ||
            !string.Equals(effectClassName, DMonFire2CaEffect, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        unitScale = HighElfUnitScale;
        return true;
    }

    static bool IsSpriteEmitter33(UcEmitterDefinition emitter)
    {
        return string.Equals(emitter.EmitterName, SpriteEmitter33Name, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(emitter.ParticleSlotName, SpriteEmitter33Alias, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGetHeBrightenUnbakedOpacity(
        string effectClassName,
        UcEmitterDefinition emitter,
        out float opacity,
        out bool ignoreMainTexAlpha)
    {
        opacity = 1f;
        ignoreMainTexAlpha = false;
        if (emitter == null ||
            !string.Equals(effectClassName, UNpcIdBuffEffect, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(emitter.DrawStyle, "PTDS_Brighten", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IsHeBrightenSprite2911(emitter))
        {
            opacity = SpriteEmitter2911Opacity;
            ignoreMainTexAlpha = true;
            return true;
        }

        if (IsHeBrightenMesh2398(emitter))
        {
            opacity = MeshEmitter2398Opacity;
            return true;
        }

        if (IsHeBrightenMesh2399(emitter))
        {
            opacity = MeshEmitter2399Opacity;
            ignoreMainTexAlpha = true;
            return true;
        }

        return false;
    }

    static bool IsHeBrightenSprite2911(UcEmitterDefinition emitter)
    {
        if (!string.Equals(emitter.EmitterName, SpriteEmitter2911Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string textureName = GetUcObjectName(emitter.TextureReference);
        return string.IsNullOrEmpty(textureName) ||
               textureName.IndexOf(AuraWooh02Atlas, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsHeBrightenMesh2398(UcEmitterDefinition emitter)
    {
        if (!string.Equals(emitter.EmitterName, MeshEmitter2398Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string meshName = GetUcObjectName(emitter.StaticMeshReference);
        if (!string.IsNullOrEmpty(meshName) &&
            meshName.IndexOf(AuraCyMesh, StringComparison.OrdinalIgnoreCase) < 0)
        {
            return false;
        }

        string textureName = GetUcObjectName(emitter.TextureReference);
        return string.IsNullOrEmpty(textureName) ||
               textureName.IndexOf(FxMt8279Atlas, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsHeBrightenMesh2399(UcEmitterDefinition emitter)
    {
        if (!string.Equals(emitter.EmitterName, MeshEmitter2399Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string meshName = GetUcObjectName(emitter.StaticMeshReference);
        if (!string.IsNullOrEmpty(meshName) &&
            meshName.IndexOf(AuraCharge01Mesh, StringComparison.OrdinalIgnoreCase) < 0)
        {
            return false;
        }

        string textureName = GetUcObjectName(emitter.TextureReference);
        return string.IsNullOrEmpty(textureName) ||
               textureName.IndexOf(FxMt0069Atlas, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool UsesPassthroughAdditiveColor(string effectClassName)
    {
        if (string.IsNullOrWhiteSpace(effectClassName))
            return false;

        return string.Equals(effectClassName, DMonFire2CaEffect, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(effectClassName, DMonFireTaEffect, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// d_mon_fire2_ca SpriteEmitter30 / Aura: authored UC color, no Boost/Gamma.
    /// Size uses High Elf Unit Scale + K World 1.1, not a per-atlas K.
    /// </summary>
    public static bool TryGetSpriteEmitter30FxMt4009(
        UcEmitterDefinition emitter,
        Texture2D currentTexture)
    {
        if (emitter == null || !IsSpriteEmitter30(emitter))
        {
            return false;
        }

        string textureName = currentTexture != null
            ? currentTexture.name
            : GetUcObjectName(emitter.TextureReference);
        return string.Equals(textureName, FxMt4009Atlas, StringComparison.OrdinalIgnoreCase);
    }

    static bool IsSpriteEmitter30(UcEmitterDefinition emitter)
    {
        return string.Equals(emitter.EmitterName, SpriteEmitter30Name, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(emitter.ParticleSlotName, SpriteEmitter30Alias, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// soul_N_stick glow: fx_m_t0000 4x4 is dumped as random cells 7..8,
    /// but the live effect uses the glow tile 7 only.
    /// </summary>
    public static bool TryCorrectFxMt0000Uv44GlowCell7(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (emitter == null ||
            emitter.TextureUSubdivisions != FxMt0000Uv ||
            emitter.TextureVSubdivisions != FxMt0000Uv ||
            emitter.SubdivisionStart != FxMt0000GlowDumpedStart ||
            emitter.SubdivisionEnd != FxMt0000GlowDumpedEnd ||
            !string.Equals(
                GetUcObjectName(emitter.TextureReference),
                FxMt0000Atlas,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        start = FxMt0000GlowCell;
        end = FxMt0000GlowCell;
        return true;
    }

    /// <summary>
    /// 4x4 atlas, Texture=fx_m_t0000, cells 14..16 or 15..15: pin both to
    /// cell 15. The dump range includes neighboring tiles.
    /// </summary>
    public static bool TryCorrectFxMt0000Uv44Cell15(
        UcEmitterDefinition emitter,
        ref int start,
        ref int end)
    {
        if (!IsFxMt0000Uv44Cell15Dump(emitter))
        {
            return false;
        }

        start = FxMt0000Cell;
        end = FxMt0000Cell;
        return true;
    }

    static bool IsFxMt0000Uv44Cell15Dump(UcEmitterDefinition emitter)
    {
        if (emitter == null ||
            emitter.TextureUSubdivisions != FxMt0000Uv ||
            emitter.TextureVSubdivisions != FxMt0000Uv)
        {
            return false;
        }

        bool isDumpedRange =
            emitter.SubdivisionStart == FxMt0000DumpedStart &&
            emitter.SubdivisionEnd == FxMt0000DumpedEnd;
        bool isPinnedCell =
            emitter.SubdivisionStart == FxMt0000Cell &&
            emitter.SubdivisionEnd == FxMt0000Cell;
        if (!isDumpedRange && !isPinnedCell)
        {
            return false;
        }

        return string.Equals(
            GetUcObjectName(emitter.TextureReference),
            FxMt0000Atlas,
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsFxMt0005Uv2Cell2Dump(UcEmitterDefinition emitter)
    {
        if (emitter == null ||
            emitter.TextureUSubdivisions != FxMt0005Uv2 ||
            emitter.TextureVSubdivisions != FxMt0005Uv2)
        {
            return false;
        }

        bool isDumpedPair =
            emitter.SubdivisionStart == FxMt0005Uv2Cell &&
            emitter.SubdivisionEnd == FxMt0005Uv2DumpedEnd;
        bool isPinnedCell =
            emitter.SubdivisionStart == FxMt0005Uv2Cell &&
            emitter.SubdivisionEnd == FxMt0005Uv2Cell;
        if (!isDumpedPair && !isPinnedCell)
        {
            return false;
        }

        return string.Equals(
            GetUcObjectName(emitter.TextureReference),
            FxMt0005Atlas,
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsFxMt0054Uv44Cell2Dump(UcEmitterDefinition emitter)
    {
        if (emitter == null ||
            emitter.TextureUSubdivisions != FxMt0054Uv ||
            emitter.TextureVSubdivisions != FxMt0054Uv)
        {
            return false;
        }

        bool isDumpedPair =
            emitter.SubdivisionStart == FxMt0054Cell &&
            emitter.SubdivisionEnd == FxMt0054DumpedEnd;
        bool isPinnedCell =
            emitter.SubdivisionStart == FxMt0054Cell &&
            emitter.SubdivisionEnd == FxMt0054Cell;
        if (!isDumpedPair && !isPinnedCell)
        {
            return false;
        }

        return string.Equals(
            GetUcObjectName(emitter.TextureReference),
            FxMt0054Atlas,
            StringComparison.OrdinalIgnoreCase);
    }

    const string FxMt0005StarAtlas = "fx_m_t0005_A";
    const float FxMt0005StarRgbBoost = 2f;

    /// <summary>
    /// Star cells 7..8 on the fx_m_t0005 family: bind fx_m_t0005_A and Boost 2.
    /// Linear additive cannot keep the blue plasma; this is the practical match.
    /// </summary>
    public static bool TryGetFxMt0005StarCell(
        UcEmitterDefinition emitter,
        Texture2D currentTexture,
        int subdivStart,
        int subdivEnd,
        out string textureName,
        out float rgbBoost)
    {
        textureName = null;
        rgbBoost = 1f;
        bool isStarRange =
            (subdivStart == FxMt0005CorrectSubdivisionStart &&
             subdivEnd == FxMt0005CorrectSubdivisionEnd) ||
            (subdivStart == FxMt0005DumpedSubdivisionStart &&
             subdivEnd == FxMt0005DumpedSubdivisionEnd);
        if (!isStarRange)
        {
            return false;
        }

        if (!IsFxMt0005Family(currentTexture != null ? currentTexture.name : null) &&
            !IsFxMt0005Family(GetUcObjectName(emitter != null ? emitter.TextureReference : null)))
        {
            return false;
        }

        textureName = FxMt0005StarAtlas;
        rgbBoost = FxMt0005StarRgbBoost;
        return true;
    }

    static bool IsFxMt0005Family(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        return name.IndexOf("fx_m_t0005", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static string GetUcObjectName(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return string.Empty;
        }

        int dot = reference.LastIndexOf('.');
        return dot >= 0 ? reference.Substring(dot + 1) : reference.Trim();
    }

    public static bool IsSkillProjectileClass(string extendsClass)
    {
        return !string.IsNullOrWhiteSpace(extendsClass) &&
               extendsClass.IndexOf("Projectile", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // Outbound caster→target projectiles (wind_strike_fl, flame_strike_ra, …).
    // NSkillProjectile without these suffixes is home-flight (target→caster / FNMover).
    static readonly string[] OutboundProjectileSuffixes =
    {
        "_fl", "_ra", "_pr"
    };

    static readonly HashSet<string> TargetTrailerClasses =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "m_u003_c",
        };

    /// <summary>
    /// skill-effects lists CastingAction LineageEffect.m_u003_a for 1090/6689,
    /// but the vampiric folder only dumps m_u003_b (orbs) + m_u003_c (target).
    /// Live CA is the shared curse_poison prefab.
    /// </summary>
    public const string SharedBodyToMindCaClassName = "bl_body_to_mind_ca";
    public const string VampiricMissingCastingClassName = "m_u003_a";
    public const string SharedBodyToMindCaPrefabPath =
        "Assets/Resources/Data/Effects/curse_poison/bl_body_to_mind_ca/bl_body_to_mind_ca.prefab";
    public const int SharedBodyToMindCaLaunchSkillId = 1157;

    /// <summary>
    /// Locked 2026-09-01 after live FNMover capture + Unity playtest.
    /// UC Speed/AccSpeed are ignored. Regen of vampiric must keep these Unity meters.
    /// </summary>
    public const float M_u003_bLockedSpeed = 0.01f;
    public const float M_u003_bLockedAcceleration = 8.57f;
    public const float M_u003_bLockedMaxSpeed = 8.57f;
    public const float M_u003_bLockedPathSideOffset = 1.11f;
    public const float M_u003_bLockedPathHeightOffset = 1.35f;
    public const float M_u003_bLockedPathStartLineFactor = -0.2f;
    public const float M_u003_bLockedPathPeelAlongLine = 0.16f;
    public const float M_u003_bLockedPathApexAlongLine = 0.19f;
    public const float M_u003_bLockedPathEarlyClimbFactor = 1f;
    public const float M_u003_bLockedMaxLifetime = 2.5f;

    /// <summary>
    /// Live VampiricTrail.log 2026-09-01 22:13 — SpriteEmitter60/62 tail.
    /// ipsRaw@+0x1E8 reads 1.0; impliedIps = maxParticles/lifetime = 30.
    /// Trail length is orbSpeed * 0.333s (10cm at start, ~30cm mid-accel, ~2.5m at cruise).
    /// </summary>
    public const float M_u003_bLockedTrailHistorySeconds = 0.333f;
    public const float M_u003_bLockedTrailTravelSeconds = 0.333f;
    public const float M_u003_bLockedTrailHeadLagPercent = 0.05f;
    public const float M_u003_bLockedTrailFadeOutStart = 0.155f;
    public const float M_u003_bLockedTrailSparkSizeMeters = 2f / 52.5f;

    public static bool IsM_u003_bHomeFlight(string classOrFolderName)
    {
        string name = StripEffectClassName(classOrFolderName);
        return string.Equals(name, "m_u003_b", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsM_u003_bHomeFlight(
        L2EffectGeneratorFolderBuilder.PlannedFolder planned)
    {
        return planned != null &&
            (IsM_u003_bHomeFlight(planned.ClassName) ||
             IsM_u003_bHomeFlight(planned.FolderName));
    }

    /// <summary>
    /// Vampiric Touch visual: home orbs (m_u003_b) + target trailer (m_u003_c).
    /// Composite then prepends shared bl_body_to_mind_ca.
    /// </summary>
    public static bool IsVampiricTouchComposite(
        IReadOnlyList<L2EffectGeneratorFolderBuilder.PlannedFolder> plannedFolders)
    {
        if (plannedFolders == null)
        {
            return false;
        }

        bool hasHomeOrbs = false;
        bool hasTargetTrailer = false;
        for (int i = 0; i < plannedFolders.Count; i++)
        {
            L2EffectGeneratorFolderBuilder.PlannedFolder planned = plannedFolders[i];
            if (planned == null)
            {
                continue;
            }

            if (IsM_u003_bHomeFlight(planned))
            {
                hasHomeOrbs = true;
            }

            if (IsTargetTrailerEffect(planned.ClassName) ||
                IsTargetTrailerEffect(planned.FolderName))
            {
                hasTargetTrailer = true;
            }
        }

        return hasHomeOrbs && hasTargetTrailer;
    }

    public static bool PlannedHasEffectClass(
        IReadOnlyList<L2EffectGeneratorFolderBuilder.PlannedFolder> plannedFolders,
        string className)
    {
        string want = StripEffectClassName(className);
        if (plannedFolders == null || want.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < plannedFolders.Count; i++)
        {
            L2EffectGeneratorFolderBuilder.PlannedFolder planned = plannedFolders[i];
            if (planned == null)
            {
                continue;
            }

            if (string.Equals(StripEffectClassName(planned.ClassName), want, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(StripEffectClassName(planned.FolderName), want, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool ShouldPrependSharedBodyToMindCa(
        IReadOnlyList<L2EffectGeneratorFolderBuilder.PlannedFolder> plannedFolders)
    {
        return IsVampiricTouchComposite(plannedFolders) &&
               !PlannedHasEffectClass(plannedFolders, SharedBodyToMindCaClassName) &&
               !PlannedHasEffectClass(plannedFolders, VampiricMissingCastingClassName);
    }

    public static L2EffectGeneratorFolderBuilder.PlannedFolder CreateSharedBodyToMindCaPlanned()
    {
        return new L2EffectGeneratorFolderBuilder.PlannedFolder
        {
            FolderName = SharedBodyToMindCaClassName,
            ClassName = SharedBodyToMindCaClassName,
            Suffix = "_ca"
        };
    }

    public static L2EffectSkillLaunchTable.LaunchRow ResolveSharedBodyToMindCaRow(int skillVisualId)
    {
        List<L2EffectSkillLaunchTable.LaunchRow> missingCa =
            L2EffectSkillLaunchTable.RowsForComposite(
                skillVisualId,
                VampiricMissingCastingClassName,
                "_ca");
        if (missingCa.Count > 0)
        {
            return missingCa[0];
        }

        if (L2EffectSkillLaunchTable.TryFindRow(
                skillVisualId,
                SharedBodyToMindCaClassName,
                out L2EffectSkillLaunchTable.LaunchRow localCa))
        {
            return localCa;
        }

        L2EffectSkillLaunchTable.TryFindRow(
            SharedBodyToMindCaLaunchSkillId,
            SharedBodyToMindCaClassName,
            out L2EffectSkillLaunchTable.LaunchRow cursePoisonCa);
        return cursePoisonCa;
    }

    static string StripEffectClassName(string classOrFolderName)
    {
        if (string.IsNullOrWhiteSpace(classOrFolderName))
        {
            return string.Empty;
        }

        string name = classOrFolderName.Trim();
        int dot = name.LastIndexOf('.');
        if (dot >= 0 && dot < name.Length - 1)
        {
            name = name.Substring(dot + 1);
        }

        return name;
    }

    public static void ApplyM_u003_bLiveHomeFlight(CompositeHomeProjectileConfig home)
    {
        if (home == null)
        {
            return;
        }

        home.speed = M_u003_bLockedSpeed;
        home.acceleration = M_u003_bLockedAcceleration;
        home.maxSpeed = M_u003_bLockedMaxSpeed;
        home.pathSideOffset = M_u003_bLockedPathSideOffset;
        home.pathHeightOffset = M_u003_bLockedPathHeightOffset;
        home.pathDistanceHeightFactor = 0f;
        home.pathStartLineFactor = M_u003_bLockedPathStartLineFactor;
        home.pathPeelAlongLine = M_u003_bLockedPathPeelAlongLine;
        home.pathApexAlongLine = M_u003_bLockedPathApexAlongLine;
        home.pathPeakHeightAlongLine = 0f;
        home.pathEarlyClimbFactor = M_u003_bLockedPathEarlyClimbFactor;
        home.pathAscentSpeedScale = 1f;
        home.pathDescentSpeedScale = 1f;
        home.maxLifetime = M_u003_bLockedMaxLifetime;
        home.mirrorDualFlight = true;
        home.usePathArc = true;
        home.rotateToVelocity = true;
        home.destroyOnArrive = true;
        home.homeAttachmentPoint = EffectAttachmentPoint.CasterCenter;
        home.homeOffset = new Vector3(0f, 0.1f, 0f);
    }

    public static void ApplyM_u003_bLiveHomeFlight(HomeFlightPart home)
    {
        if (home == null)
        {
            return;
        }

        home.speed = M_u003_bLockedSpeed;
        home.acceleration = M_u003_bLockedAcceleration;
        home.maxSpeed = M_u003_bLockedMaxSpeed;
        home.pathSideOffset = M_u003_bLockedPathSideOffset;
        home.pathHeightOffset = M_u003_bLockedPathHeightOffset;
        home.pathDistanceHeightFactor = 0f;
        home.pathStartLineFactor = M_u003_bLockedPathStartLineFactor;
        home.pathPeelAlongLine = M_u003_bLockedPathPeelAlongLine;
        home.pathApexAlongLine = M_u003_bLockedPathApexAlongLine;
        home.pathPeakHeightAlongLine = 0f;
        home.pathEarlyClimbFactor = M_u003_bLockedPathEarlyClimbFactor;
        home.pathAscentSpeedScale = 1f;
        home.pathDescentSpeedScale = 1f;
        home.maxLifetime = M_u003_bLockedMaxLifetime;
        home.mirrorDualFlight = true;
        home.usePathArc = true;
        home.rotateToVelocity = true;
        home.destroyOnArrive = true;
        home.homeAttachmentPoint = EffectAttachmentPoint.CasterCenter;
        home.homeOffset = new Vector3(0f, 0.1f, 0f);
    }

    /// <summary>
    /// Target→caster orb. UC: extends NSkillProjectile and is not an outbound _fl/_ra/_pr shot.
    /// </summary>
    public static bool IsHomeFlightProjectile(string className, string extendsClass)
    {
        if (IsM_u003_bHomeFlight(className))
        {
            return true;
        }

        if (!IsSkillProjectileClass(extendsClass))
        {
            return false;
        }

        string name = (className ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < OutboundProjectileSuffixes.Length; i++)
        {
            if (name.EndsWith(OutboundProjectileSuffixes[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Hit-pawn trailer (m_u003_c): ShotAction attach_on=9 on the skill target.
    /// PHYS_Trailer only means "follow whoever we are attached to" — caster CA
    /// trailers (m_u004_a / m_u008_a) must not be treated as target shots.
    /// </summary>
    public static bool IsTargetTrailerEffect(string className)
    {
        string name = (className ?? string.Empty).Trim();
        return name.Length > 0 && TargetTrailerClasses.Contains(name);
    }

    /// <summary>
    /// ProjectileManager maps imported mesh +X onto flight (LookRotation * +90).
    /// UC actor-X motion is written into that same object space, so raw UC -X
    /// travels anti-flight. Align X for NSkillProjectile emitters that actually
    /// move on actor X and do not use PTVD (radial from owner).
    /// Detected from UC `extends …Projectile`, not a per-emitter name list.
    /// </summary>
    public static bool ShouldAlignActorXWithProjectileFlight(
        string effectClassName,
        string extendsClass,
        UcEmitterDefinition emitter)
    {
        if (emitter == null || !IsSkillProjectileClass(extendsClass))
        {
            return false;
        }

        if (HasPtvd(emitter.GetVelocityDirectionFrom))
        {
            return false;
        }

        if (!HasActorXMotion(emitter))
        {
            return false;
        }

        string key = (effectClassName ?? string.Empty).Trim() + "/" +
                     (emitter.EmitterName ?? string.Empty).Trim();
        return !SkipAlignActorXWithProjectileFlight.Contains(key);
    }

    static bool HasPtvd(string getVelocityDirectionFrom)
    {
        return !string.IsNullOrWhiteSpace(getVelocityDirectionFrom) &&
               getVelocityDirectionFrom.StartsWith("PTVD_", StringComparison.OrdinalIgnoreCase);
    }

    static bool HasActorXMotion(UcEmitterDefinition emitter)
    {
        if (Mathf.Abs(emitter.StartLocationOffset.x) > ActorXEpsilon ||
            Mathf.Abs(emitter.Acceleration.x) > ActorXEpsilon)
        {
            return true;
        }

        return Mathf.Abs(emitter.StartVelocityRange.X.Min) > ActorXEpsilon ||
               Mathf.Abs(emitter.StartVelocityRange.X.Max) > ActorXEpsilon;
    }
}
#endif
