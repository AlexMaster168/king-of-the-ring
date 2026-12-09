using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// Создаёт сцену Boxing.unity и добавляет её в Build Settings.
/// Сама игра собирается кодом (GameManager.Boot) — в сцене ничего настраивать не нужно.
public static class BoxingSetup
{
    const string ScenePath = "Assets/Scenes/Boxing.unity";

    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (UnityEngine.Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            EnsureMaterial();
            if (!File.Exists(ScenePath)) Setup();
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorSceneManager.OpenScene(ScenePath);
        };
    }

    const string MatPath = "Assets/Resources/BoxingBase.mat";

    static void EnsureMaterial()
    {
        if (File.Exists(MatPath)) return;
        Directory.CreateDirectory("Assets/Resources");
        AssetDatabase.CreateAsset(new UnityEngine.Material(UnityEngine.Shader.Find("Standard")), MatPath);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Бокс/Пересоздать сцену")]
    public static void Setup()
    {
        EnsureMaterial();
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }
}
