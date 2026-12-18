#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Creates the game camera from the UNR SceneManager data, not the editor's free camera.</summary>
public static class L2SquareLobby
{
    public static void Place(L2SquareContext ctx, string dataFile)
    {
        L2LobbySceneFile file = L2SquareBuilder.Read<L2LobbySceneFile>(dataFile);
        if (file.scenes == null || file.scenes.Count == 0)
            return;

        var root = new GameObject("UNR Lobby Camera");
        SceneManager.MoveGameObjectToScene(root, ctx.Scene);
        root.tag = "MainCamera";
        Camera camera = root.AddComponent<Camera>();
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 10000f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        root.AddComponent<AudioListener>();
        root.AddComponent<L2LobbyCamera>().Configure(file.scenes.ToArray(), "Default_initial_Warp");
        Debug.Log("UNR Lobby camera scenes=" + file.scenes.Count + " initial=Default_initial_Warp");
    }
}
#endif
