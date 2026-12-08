using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// POLISH (editor only): Tools > Polish > WebGL Test Build.
/// Builds the game for WebGL into Builds/WebGL-Test (ignored by git) to check that everything
/// still builds. Your own WEBGL_FILE folder is not touched. Summary in Temp/LHWebGL.txt.
/// </summary>
public static class LHBuildTest
{
    [MenuItem("Tools/Polish/WebGL Test Build")]
    public static void Build()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "Builds/WebGL-Test",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var sb = new StringBuilder();
        sb.AppendLine("result=" + report.summary.result);
        sb.AppendLine("errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings);
        sb.AppendLine("size=" + (report.summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB  time=" + report.summary.totalTime);
        sb.AppendLine("scenes=" + string.Join(", ", scenes));
        foreach (var step in report.steps)
            foreach (var m in step.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception)
                    sb.AppendLine("ERROR: " + m.content);
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHWebGL.txt", sb.ToString());
        Debug.Log("[Polish] WebGL test build: " + report.summary.result);
    }
}
