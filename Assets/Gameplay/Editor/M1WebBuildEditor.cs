using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Build WebXR คลิกเดียว: เลขรุ่นถัดไป → Builds/WedXr/WedXr{N} + zip CookverseThai_WebXR_v{N}.zip (ไฟล์อยู่ชั้นบนสุด ลาก zip ขึ้น Netlify ได้เลย)
// ตั้ง Enable Exceptions = Full Without Stacktrace ให้ error ไม่ทำเกมค้างทั้งเกม
public static class M1WebBuildEditor
{
    private const string Root = "Builds/WedXr";

    [MenuItem("Tools/Cookverse Thai/Build WebXR (Next Version + Zip)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Build] หยุด Play ก่อน");
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
        {
            Debug.LogError("[Build] แพลตฟอร์มตอนนี้ไม่ใช่ Web · เปิด File › Build Profiles แล้ว Switch เป็น Web ก่อน");
            return;
        }

        Directory.CreateDirectory(Root);
        int next = Directory.GetDirectories(Root).Select(Path.GetFileName)
            .Concat(Directory.GetFiles(Root, "*.zip").Select(Path.GetFileNameWithoutExtension))
            .Select(n => Regex.Match(n, @"(\d+)$"))
            .Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value))
            .DefaultIfEmpty(0).Max() + 1;

        string folder = $"{Root}/WedXr{next}";
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[Build] ไม่มีฉากใน Build Settings");
            return;
        }

        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
        AssetDatabase.SaveAssets();

        Debug.Log($"[Build] เริ่ม Build v{next} ({string.Join(", ", scenes)}) → {folder}");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = folder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[Build] ไม่สำเร็จ: {report.summary.result} · error {report.summary.totalErrors}");
            return;
        }

        string zip = $"{Root}/CookverseThai_WebXR_v{next}.zip";
        if (File.Exists(zip)) File.Delete(zip);
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) == ".DS_Store") continue;
                string entry = Path.GetRelativePath(folder, file).Replace('\\', '/');
                archive.CreateEntryFromFile(file, entry, System.IO.Compression.CompressionLevel.Optimal);
            }
        }

        long mb = new FileInfo(zip).Length / (1024 * 1024);
        Debug.Log($"[Build] เสร็จ v{next} · zip {mb} MB → {zip} · ลาก zip ขึ้น Netlify แล้วเปิดในแว่นด้วย ?v={next}");
        EditorUtility.RevealInFinder(zip);
    }
}
