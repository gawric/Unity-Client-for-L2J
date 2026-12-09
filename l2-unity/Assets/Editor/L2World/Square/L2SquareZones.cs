#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/** Attaches the authored UNR zone tree to the generated square scene. */
public static class L2SquareZones {
    public static void Place(L2SquareContext ctx, string dataFile) {
        TextAsset source = AssetDatabase.LoadAssetAtPath<TextAsset>(dataFile);
        if (source == null) {
            throw new FileNotFoundException("Zone environment JSON was not imported", dataFile);
        }
        var root = new GameObject("ZoneEnvironments");
        SceneManager.MoveGameObjectToScene(root, ctx.Scene);
        L2ZoneEnvironment environment = root.AddComponent<L2ZoneEnvironment>();
        environment.zoneFile = source;
        environment.Reload();
        Debug.Log("UNR ZoneEnvironments zones=" + environment.ZoneCount
                + " nodes=" + environment.NodeCount + " source=" + dataFile);
    }
}
#endif
