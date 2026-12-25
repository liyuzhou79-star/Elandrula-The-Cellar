using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Elandrula.EditorTools
{
    // Enters play mode; ElandrulaGame.MenuShotRoutine
    // (UNITY_EDITOR, -menushot arg) renders menu-v014.png.
    public static class MenuShot
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            EditorApplication.isPlaying = true;
        }
    }
}
