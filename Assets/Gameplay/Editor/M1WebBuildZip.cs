using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// บิลด์ WebXR แล้ว zip พร้อมขึ้นเว็บ ในคลิกเดียว
// - เซฟฉากที่เปิดอยู่ก่อน · ใช้ฉากที่เปิดใน Build Profiles (GameplayTest_M1)
// - เลขเวอร์ชันถัดไปอัตโนมัติ: Builds/WedXr/WedXrNN → Builds/WedXr/CookverseThai_WebXR_vNN.zip
public static class M1WebBuildZip
{
    private const string Root = "Builds/WedXr";

    [MenuItem("Tools/Cookverse Thai/M1/Build Web + Zip")]
    public static void BuildAndZip()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Directory.CreateDirectory(Root);
        int next = Directory.GetDirectories(Root).Concat(Directory.GetFiles(Root, "*.zip"))
            .Select(p => Regex.Match(Path.GetFileName(p), @"(?:WedXr|_v)(\d+)"))
            .Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max() + 1;

        string outDir = $"{Root}/WedXr{next}";
        string zipPath = $"{Root}/CookverseThai_WebXR_v{next}.zip";
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) { Debug.LogError("[บิลด์เว็บ] ไม่มีฉากที่เปิดใช้ใน Build Profiles"); return; }

        Debug.Log($"[บิลด์เว็บ] เริ่มบิลด์ v{next}: {string.Join(", ", scenes)}");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[บิลด์เว็บ] บิลด์ไม่ผ่าน ({report.summary.result}) ดู error ด้านบน");
            return;
        }

        if (File.Exists(zipPath)) File.Delete(zipPath);
        ZipFile.CreateFromDirectory(outDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, false);
        long mb = new FileInfo(zipPath).Length / (1024 * 1024);
        Debug.Log($"[บิลด์เว็บ] เสร็จ: {Path.GetFullPath(zipPath)} ({mb} MB) · ใน zip มี index.html, Build/, TemplateData/");
        EditorUtility.RevealInFinder(zipPath);
    }
}
