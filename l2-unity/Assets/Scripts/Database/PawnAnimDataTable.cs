using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Decoded StreamingAssets/Data/Meta/PawnAnimData.txt.
/// Float keys and weapon slots retain their original PawnAnimData.dat values.
/// </summary>
public sealed class PawnAnimDataTable
{
    public const int NonAttackSpeedRateKey = 421;
    public const int WalkAnimRateKey = 422;
    public const int RunAnimRateKey = 423;

    private const string RelativePath = "Data/Meta/PawnAnimData.txt";
    private static PawnAnimDataTable _instance;

    public static PawnAnimDataTable Instance
    {
        get
        {
            if (_instance == null)
                _instance = new PawnAnimDataTable();
            return _instance;
        }
    }

    private sealed class PawnAnimRecord
    {
        public readonly Dictionary<int, Dictionary<int, float>> ValuesByKey =
            new Dictionary<int, Dictionary<int, float>>();
    }

    private readonly Dictionary<string, PawnAnimRecord> _records =
        new Dictionary<string, PawnAnimRecord>(StringComparer.OrdinalIgnoreCase);

    public int RecordCount => _records.Count;
    public int ValueCount { get; private set; }

    public void Initialize()
    {
        _records.Clear();
        ValueCount = 0;

        string dataPath = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(dataPath))
        {
            Debug.LogWarning("[L2PAWN_DATA] File not found: " + dataPath);
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;

                string name = null;
                int key = -1;
                int weapon = -1;
                float value = 0f;
                bool hasValue = false;

                string[] columns = line.Split('\t');
                for (int i = 1; i < columns.Length; i++)
                {
                    string[] pair = columns[i].Split(new[] { '=' }, 2);
                    if (pair.Length != 2)
                        continue;

                    switch (pair[0])
                    {
                        case "name":
                            name = pair[1];
                            break;
                        case "key":
                            int.TryParse(pair[1], out key);
                            break;
                        case "weapon":
                            int.TryParse(pair[1], out weapon);
                            break;
                        case "value":
                            hasValue = float.TryParse(pair[1], NumberStyles.Float,
                                CultureInfo.InvariantCulture, out value);
                            break;
                    }
                }

                if (string.IsNullOrEmpty(name))
                    continue;
                if (!_records.TryGetValue(name, out PawnAnimRecord record))
                {
                    record = new PawnAnimRecord();
                    _records.Add(name, record);
                }

                if (!hasValue || key < 0 || weapon < 0)
                    continue;
                if (!record.ValuesByKey.TryGetValue(key, out Dictionary<int, float> byWeapon))
                {
                    byWeapon = new Dictionary<int, float>();
                    record.ValuesByKey.Add(key, byWeapon);
                }
                byWeapon[weapon] = value;
                ValueCount++;
            }
        }

        Debug.Log("[L2PAWN_DATA] records=" + RecordCount + " values=" + ValueCount);
    }

    public bool TryGetRate(string rigName, int key, int weaponSlot, out float value)
    {
        value = 0f;
        if (string.IsNullOrEmpty(rigName) || weaponSlot < 0)
            return false;
        if (!_records.TryGetValue(rigName, out PawnAnimRecord record))
            return false;
        if (!record.ValuesByKey.TryGetValue(key, out Dictionary<int, float> byWeapon))
            return false;
        return byWeapon.TryGetValue(weaponSlot, out value);
    }
}
