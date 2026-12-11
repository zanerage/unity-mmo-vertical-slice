using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MmoSlice.EditorTools
{
    public static class BuildTools
    {
        #region State

        private const string ScenePath = "Assets/MmoSlice/Demo/Scenes/World.unity";
        private const string WindowsPath = "Builds/Windows/MmoSlice.exe";
        private const string LinuxServerPath = "Builds/LinuxServer/MmoServer.x86_64";

        #endregion

        #region Public API

        [MenuItem("Tools/MMO Slice/Build/Windows Player")]
        public static void BuildWindowsPlayer()
        {
            Build(BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player, WindowsPath);
        }

        [MenuItem("Tools/MMO Slice/Build/Linux Dedicated Server")]
        public static void BuildLinuxServer()
        {
            Build(BuildTarget.StandaloneLinux64, StandaloneBuildSubtarget.Server, LinuxServerPath);
        }

        #endregion

        #region Private Methods

        private static void Build(BuildTarget target, StandaloneBuildSubtarget subtarget, string path)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                Debug.LogError("Build support for " + target + " is not installed. Add the module in Unity Hub and try again.");
                return;
            }

            PlayerSettings.runInBackground = true;

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                subtarget = (int)subtarget,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("Build succeeded: " + path + " (" + (summary.totalSize / (1024 * 1024)) + " MB)");
            }
            else
            {
                Debug.LogError("Build failed: " + summary.result + " with " + summary.totalErrors + " errors.");
            }
        }

        #endregion
    }
}
