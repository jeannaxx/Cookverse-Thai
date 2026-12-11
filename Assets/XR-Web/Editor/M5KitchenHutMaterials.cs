using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// สร้างวัสดุ URP Lit ของเรือนครัว (ฉาก Blender KitchenHut) จาก KitchenHut_Materials.json (เขียนออกจาก Blender)
// แล้วผูกแทนวัสดุที่ FBX สร้างเอง เพราะวัสดุใน Blender หลายตัวเอาภาพไปคูณสี (ไม้ หลังคา พื้น)
// ซึ่ง FBX ส่งมาไม่ได้ ทำให้ใน Unity เห็นเป็นสีเทา
// ทำงานเองเมื่อไฟล์ json ถูก import/แก้ หรือกดเมนู Tools > Cookverse Thai > M5 > Build KitchenHut Materials
public class M5KitchenHutMaterials : AssetPostprocessor
{
    private const string Root = "Assets/XR-Web/Art/KitchenHut";
    private const string JsonPath = Root + "/KitchenHut_Materials.json";
    // ตะกร้าเก็บผัก + ผักแบบทั้งชิ้น/หั่นแล้ว (Docs/Model/ThaiKitchen/Unity/kh_export_garden_items.py) · ชื่อซ้ำใช้ของเรือนครัว
    private const string GardenJsonPath = Root + "/Garden/Garden_Materials.json";
    private const string MatDir = Root + "/Materials";
    private const string TexDir = Root + "/Textures";

    [System.Serializable] private class Entry
    {
        public string name;
        public float[] baseColor;
        public string baseMap;
        public string normalMap;
        public float metallic;
        public float smoothness = 0.5f;
        public bool alphaClip;
        public bool transparent;
        public bool doubleSided;   // เห็นทั้ง 2 ด้าน (ภูเขา/แนวป่า ที่หน้าบางส่วนหันออกนอกบ้าน)
        public float[] emission;
    }

    [System.Serializable] private class Manifest { public Entry[] materials; }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (imported.Any(p => p.Replace('\\', '/') == JsonPath || p.Replace('\\', '/') == GardenJsonPath))
            EditorApplication.delayCall += Build;
    }

    [MenuItem("Tools/Cookverse Thai/M5/Build KitchenHut Materials")]
    public static void Build()
    {
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
        if (json == null) { Debug.LogWarning("ไม่พบ " + JsonPath); return; }
        var manifest = JsonUtility.FromJson<Manifest>(json.text);
        var gardenJson = AssetDatabase.LoadAssetAtPath<TextAsset>(GardenJsonPath);
        if (gardenJson != null)
        {
            var names = new System.Collections.Generic.HashSet<string>(manifest.materials.Select(e => e.name));
            var extra = JsonUtility.FromJson<Manifest>(gardenJson.text).materials.Where(e => !names.Contains(e.name));
            manifest.materials = manifest.materials.Concat(extra).ToArray();
        }
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) { Debug.LogError("ไม่พบ shader URP Lit"); return; }

        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");

        var made = new System.Collections.Generic.Dictionary<string, Material>();
        int missingTex = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (var e in manifest.materials)
            {
                string path = MatDir + "/" + e.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool isNew = mat == null;
                if (isNew) mat = new Material(shader);
                mat.shader = shader;
                Setup(mat, e, ref missingTex);
                if (isNew) AssetDatabase.CreateAsset(mat, path);
                else EditorUtility.SetDirty(mat);
                made[e.name] = mat;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();

        // ผูกวัสดุใหม่เข้ากับ FBX ทุกไฟล์ในโฟลเดอร์
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string fbx = AssetDatabase.GUIDToAssetPath(guid);
            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (mi == null) continue;
            bool changed = false;
            var existing = mi.GetExternalObjectMap();
            foreach (var src in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
            {
                if (!made.TryGetValue(src.name, out var target)) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name);
                if (existing.TryGetValue(id, out var cur) && cur == target) continue;
                mi.AddRemap(id, target);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }
        Debug.Log($"[KitchenHut] สร้าง/อัปเดตวัสดุ {made.Count} ชิ้น" + (missingTex > 0 ? $" · หา texture ไม่เจอ {missingTex}" : ""));
    }

    private static Texture2D Tex(string name, ref int missing)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { TexDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        missing++;
        Debug.LogWarning("[KitchenHut] หา texture ไม่เจอ: " + name);
        return null;
    }

    // ค่าสีจาก Blender เป็น linear: แปลงเป็น gamma เพราะช่องสีของวัสดุ Unity เก็บแบบ sRGB
    private static Color Col(float[] c) =>
        new Color(c[0], c[1], c[2], c.Length > 3 ? c[3] : 1f).gamma;

    private static void Setup(Material m, Entry e, ref int missing)
    {
        var bc = e.baseColor != null && e.baseColor.Length >= 3 ? e.baseColor : new[] { 1f, 1f, 1f, 1f };
        var col = Col(bc);
        col.a = bc.Length > 3 ? bc[3] : 1f;
        m.SetColor("_BaseColor", col);
        m.SetTexture("_BaseMap", Tex(e.baseMap, ref missing));
        m.SetFloat("_Metallic", e.metallic);
        m.SetFloat("_Smoothness", e.smoothness);

        var nrm = Tex(e.normalMap, ref missing);
        if (nrm != null)
        {
            // texture ที่ import ไปก่อนมีกฎ _nor_gl ยังเป็นภาพธรรมดา: ตั้งเป็น Normal map
            var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nrm)) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }
        m.SetTexture("_BumpMap", nrm);
        if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");

        // ค่าเริ่มต้น: ทึบ
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_Cull", 2f);
        m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f);
        m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Opaque");
        m.renderQueue = -1;

        if (e.alphaClip)
        {
            // ใบไม้: ตัดส่วนโปร่ง + เห็น 2 ด้าน
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else if (e.transparent)
        {
            // แก้ว พลาสติกใส น้ำแข็ง
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
            m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        if (e.doubleSided) m.SetFloat("_Cull", 0f);

        if (e.emission != null && e.emission.Length >= 3)
        {
            m.SetColor("_EmissionColor", new Color(e.emission[0], e.emission[1], e.emission[2]).gamma);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        else
        {
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
        }
    }
}
