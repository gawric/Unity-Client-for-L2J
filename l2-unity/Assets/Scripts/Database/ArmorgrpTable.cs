using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class ArmorgrpTable {
    private static ArmorgrpTable _instance;
    public static ArmorgrpTable Instance {
        get {
            if (_instance == null) {
                _instance = new ArmorgrpTable();
            }

            return _instance;
        }
    }

    private Dictionary<int, Armorgrp> _armorgrps;

    public Dictionary<int, Armorgrp> ArmorGrps { get { return _armorgrps; } }


    public void Initialize() {
        ReadArmorGrpDat();
        ReadArmorInterlude();
    }

    public  Armorgrp GetArmor(int armor)
    {
        if(_armorgrps.ContainsKey(armor)) return _armorgrps[armor];
        return null;
    }

    private void ReadArmorGrpDat() {
        _armorgrps = new Dictionary<int, Armorgrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Armorgrp_Classic.txt");
        if (!File.Exists(dataPath)) {
            // Debug.LogWarning("File not found: " + dataPath);
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                Armorgrp armorgrp = new Armorgrp();
                armorgrp.FirstModel = new string[ModelTable.RACE_COUNT];
                armorgrp.FirstTexture = new string[ModelTable.RACE_COUNT];

                armorgrp.AllModels = new List<List<string>>(ModelTable.RACE_COUNT);
                InitializeList(armorgrp.AllModels);

                armorgrp.AllTextures = new List<List<string>>(ModelTable.RACE_COUNT);
                InitializeList(armorgrp.AllTextures);

                string[] keyvals = line.Split('\t');
                string armor_type = "";

                for (int i = 0; i < keyvals.Length; i++) {
                    if(!keyvals[i].Contains("=")) {
                        continue;
                    }

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];
                    
                    if(DatUtils.ParseBaseAbstractItemGrpDat(armorgrp, key, value)) {
                        continue;
                    }


                    switch (key) {                
                        case "body_part": //artifact_a1 = chest, artifact_a2 = legs, artifact_a3 = boots, head = head, artifactbook = gloves, rfinger, lfinger, rear, lear, onepiece,
                            armorgrp.BodyPart = ItemSlotParser.ParseBodyPart(value); //TODO for fullbody store 2 models and textures for one item
                            break;
                        case "armor_type":
                            armorgrp.ArmorType = ArmorClassifier.GetArmorType(DatUtils.CleanupString(value));
                            break;
                        case "m_HumnFigh":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MFighter, value);
                            break;
                        case "f_HumnFigh":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FFighter, value);
                            break;
                        case "m_DarkElf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MDarkElf, value);
                            break;
                        case "f_DarkElf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FDarkElf, value);
                            break;
                        case "m_Dorf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MDwarf, value);
                            break;
                        case "f_Dorf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FDwarf, value);
                            break;
                        case "m_Elf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MElf, value);
                            break;
                        case "f_Elf":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FElf, value);
                            break;
                        case "m_HumnMyst":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MMagic, value);
                            break;
                        case "f_HumnMyst":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FMagic, value);
                            break;
                        case "m_OrcFigh":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MOrc, value);
                            break;
                        case "f_OrcFigh":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FOrc, value);
                            break;
                        case "m_OrcMage":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.MShaman, value);
                            break;
                        case "f_OrcMage":
                            AssignRaceVisual(armorgrp, CharacterRaceAnimation.FShaman, value);
                            break;
                        case "mp_bonus": //mp_bonus=0
                            armorgrp.MpBonus = int.Parse(value);
                            break;
                        case "weight": //weight
                            armorgrp.Weight = int.Parse(value);
                            break;
                    }
                }

               // ArmorType armorTyme = ArmorClassifier.GetArmorType(armor_type);


                _armorgrps.TryAdd(armorgrp.ObjectId, armorgrp);
            }

            // Debug.Log($"Successfully imported {_armorgrps.Count} armorgrp(s)");
        }
    }
    //329 PDef
    //330 Mdef
    //331 MpBonus

    private int indexPdef = 329;
    private int indexMdef = 330;
    private int indexMpBouns = 331;
    public void ReadArmorInterlude()
    {
        //_actionsInterlude = new Dictionary<int, ActionData>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Armorgrp_interlude.txt");

        using (StreamReader reader = new StreamReader(dataPath))
        {
            string line;
            int index = 0;
            while ((line = reader.ReadLine()) != null)
            {
                //string[] test = line.Split('\t');
                if (index != 0)
                {
                    string[] ids = line.Split('\t');
                    int id = Int32.Parse(ids[1]);
  
                    if (_armorgrps.ContainsKey(id))
                    {
                        Armorgrp grp = _armorgrps[id];
                        
                        if (IsIndexValid(ids, indexPdef))
                        {
                            grp.PDef  = Int32.Parse(ids[indexPdef]);
                        }
                        if (IsIndexValid(ids, indexMdef))
                        {
                            grp.MDef  = Int32.Parse(ids[indexMdef]);
                        }
                        if (IsIndexValid(ids, indexMpBouns))
                        {
                            grp.MpBonus = Int32.Parse(ids[indexMpBouns]);
                        }

                    }
                }

                index++;
            }

        }
    }


    /// <summary>
    /// Armorgrp stores meshes and textures as two groups:
    /// {{[mesh];[mesh2]};{[texture];[texture2]}}.
    /// The flat split puts mesh2 into the second slot, so every race reads
    /// the texture from the second group. None is skipped when picking the
    /// primary mesh and the material key.
    /// </summary>
    static void AssignRaceVisual(Armorgrp armorgrp, CharacterRaceAnimation race, string value)
    {
        byte index = (byte)race;
        List<List<string>> groups = DatUtils.ParseMultiArray(value);
        List<string> models = groups.Count > 0 ? groups[0] : null;
        List<string> textures = groups.Count > 1 ? groups[1] : null;
        armorgrp.AllModels[index] = models;
        armorgrp.AllTextures[index] = textures;
        armorgrp.FirstModel[index] = FirstUsableToken(models);
        armorgrp.FirstTexture[index] = FirstUsableToken(textures);
    }

    static string FirstUsableToken(List<string> tokens)
    {
        if (tokens == null)
            return null;

        for (int i = 0; i < tokens.Count; i++)
        {
            string token = tokens[i];
            if (string.IsNullOrEmpty(token))
                continue;
            if (token.Equals("None", StringComparison.OrdinalIgnoreCase))
                continue;
            if (token.IndexOf('.') < 0)
                continue;
            return token;
        }

        return null;
    }

    private void InitializeList(List<List<string>> multilist)
    {
        for (int i =0; i < ModelTable.RACE_COUNT; i++)
        {
            multilist.Add(null);
        }

    }
    bool IsIndexValid<T>(T[] array, int index)
    {
        return index >= 0 && index < array.Length;
    }
}
