using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// Сборка из командной строки (её вызывает build.bat):
/// Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindows -buildOutput Build/Windows/KingOfTheRing.exe
public static class BuildScript
{
    const string DefaultOutput = "Build/Windows/KingOfTheRing.exe";

    [MenuItem("Бокс/Собрать Windows-билд")]
    public static void BuildWindows()
    {
        string output = GetArg("-buildOutput") ?? DefaultOutput;
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Boxing.unity" },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log($"BUILD {s.result}: {output}, {s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0} s, errors={s.totalErrors}");
        if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
