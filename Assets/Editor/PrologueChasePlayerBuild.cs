using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// The standalone macOS player: the whole game flow (title, the comic's slot, the chase, the prison). Only these go in;
/// the project's shared scene list (Build Settings) is not touched. A universal binary, so it runs on Intel and
/// Apple Silicon Macs alike.
///
/// From the Unity CLI (the Editor must not have the project open):
///   unity build . --target StandaloneOSX --execute-method PrologueChasePlayerBuild.Build --output-path "Builds/Blackridge/Blackridge.app"
/// Or from the Editor: Tools > Blackridge > Build macOS App.
/// </summary>
public static class PrologueChasePlayerBuild
{
    public static readonly string[] Scenes =
    {
        TitleScreenBuilder.ScenePath, "Assets/Scenes/PrologueComic.unity", "Assets/Scenes/Prologue_Chase.unity", "Assets/Scenes/HMP_Blackridge_Compound.unity",
    };
    const string DefaultOutput = "Builds/Blackridge/Blackridge.app";

    [MenuItem("Tools/Blackridge/Build macOS App")]
    public static void BuildFromMenu() => Run(DefaultOutput, false);

    /// <summary>Entry point for <c>unity build --execute-method</c>; honours -buildOutput.</summary>
    public static void Build() => Run(OutputArg() ?? DefaultOutput, Application.isBatchMode);

    static void Run(string output, bool exitWithCode)
    {
        foreach (var s in Scenes)
            if (!File.Exists(s)) { Fail($"Missing scene {s}. Build it first (Tools > Blackridge).", exitWithCode); return; }
        if (!output.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) output += ".app";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

#if UNITY_EDITOR_OSX
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
#endif
        var options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = output,
            target = BuildTarget.StandaloneOSX,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        if (summary.result != BuildResult.Succeeded)
        {
            Fail($"Build {summary.result}: {summary.totalErrors} error(s). See the log above.", exitWithCode);
            return;
        }
        Debug.Log($"[PrologueChaseBuild] Built {Path.GetFullPath(output)}: {summary.totalSize / (1024f * 1024f):F0} MB in {summary.totalTime.TotalSeconds:F0} s");
    }

    static string OutputArg()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-buildOutput") return args[i + 1];
        return null;
    }

    static void Fail(string message, bool exitWithCode)
    {
        Debug.LogError("[PrologueChaseBuild] " + message);
        if (exitWithCode) EditorApplication.Exit(1);
    }
}
