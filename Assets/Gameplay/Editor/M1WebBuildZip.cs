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

        OptimizeForWeb();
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
        Debug.Log($"[บิลด์เว็บ] Build/ = {DirMB(outDir + "/Build")} MB");
        Debug.Log($"[บิลด์เว็บ] เสร็จ: {Path.GetFullPath(zipPath)} ({mb} MB) · ใน zip มี index.html, Build/, TemplateData/");
        EditorUtility.RevealInFinder(zipPath);
    }

    private static long DirMB(string dir) =>
        Directory.Exists(dir) ? Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / (1024 * 1024) : 0;

    // ---------- ลดขนาดเว็บ (เฉพาะแพลตฟอร์ม Web ไม่กระทบบิลด์ Quest) ----------
    // ไฟล์บิลด์ใหญ่เพราะพื้นผิว (74%) และ mesh บ้าน (17%)
    // - พื้นผิว: ใหญ่สุด 1024 · normal map 512 · บีบแบบ Crunch
    // - mesh บ้าน: Mesh Compression ระดับกลาง
    // - ไฟล์บิลด์บีบแบบ Brotli (เล็กกว่า Gzip ~15–20%, มี fallback ถ้าเซิร์ฟเวอร์ไม่ส่ง header)
    private static readonly string[] TextureFolders =
    {
        "Assets/XR-Web/Art/ThaiHouse", "Assets/Gameplay/Art", "Assets/Gameplay/Characters",
    };
    private const string WebPlatform = "WebGL";

    [MenuItem("Tools/Cookverse Thai/M1/Optimize Assets For Web")]
    public static void OptimizeForWeb()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;

        int tex = 0, mesh = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", TextureFolders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool normal = ti.textureType == TextureImporterType.NormalMap;
                int max = normal ? 512 : 1024;
                var ps = ti.GetPlatformTextureSettings(WebPlatform);
                int want = Mathf.Min(max, ti.maxTextureSize);
                if (ps.overridden && ps.maxTextureSize == want && ps.crunchedCompression && ps.compressionQuality == 50) continue;
                ps.overridden = true;
                ps.maxTextureSize = want;
                ps.format = TextureImporterFormat.Automatic;
                ps.textureCompression = TextureImporterCompression.Compressed;
                ps.crunchedCompression = true;
                ps.compressionQuality = 50;
                ti.SetPlatformTextureSettings(ps);
                ti.SaveAndReimport();
                tex++;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/XR-Web/Art/ThaiHouse" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                if (mi.meshCompression == ModelImporterMeshCompression.Medium) continue;
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.SaveAndReimport();
                mesh++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log($"[บิลด์เว็บ] ลดขนาดสำหรับเว็บ: พื้นผิว {tex} ไฟล์ · mesh {mesh} ไฟล์ · บีบไฟล์แบบ Brotli");
    }
}
