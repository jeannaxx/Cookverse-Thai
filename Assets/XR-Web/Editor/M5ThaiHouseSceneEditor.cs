using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// บ้านไทยจริง (FBX 5 ชุดจาก Blender) ในรูป Prefab เพื่อให้ 2 คนทำงานพร้อมกันได้โดยไม่ชนกันในไฟล์ฉาก
//   M5 (วางบ้าน)  : แก้/สร้างใหม่แค่ Assets/XR-Web/Art/ThaiHouse/ThaiHouse.prefab  (เมนู Build Thai House Prefab)
//   M1 (ระบบเล่น) : วาง prefab ลงฉาก GameplayTest_M1 ครั้งเดียว (เมนู Put Thai House In Scene) แล้วเซฟฉาก
//   ครั้งต่อไปที่ M5 แก้บ้าน ฉากของ M1 อัปเดตเองเมื่อ merge ไม่ต้องแก้ไฟล์ฉาก
//
// Put Thai House In Scene:
// - วาง ThaiHouse.prefab ใต้ Enivronment (สร้าง prefab ให้ก่อนถ้ายังไม่มี)
// - เลื่อนในแนวราบให้ครัวจริงตรงกับ Kitchen_Blockout เดิม (ไม่เลื่อนขึ้นลง พื้นดินอยู่ที่ y = 0)
// - ปิด (ไม่ลบ) บ้านจำลอง House/Roof/Connector/Ground_Blockout · Garden_Blockout ยังเปิด (ขั้นตอนเก็บผักใช้อยู่)
// - ตั้งแสงรอบตัวของฉากให้ในบ้านไม่มืด
// กดซ้ำได้ · Undo ได้ (Cmd+Z)
public static class M5ThaiHouseSceneEditor
{
    private const string Folder = "Assets/XR-Web/Art/ThaiHouse/";
    private const string PrefabPath = Folder + "ThaiHouse.prefab";
    private const string InstanceName = "ThaiHouse";
    private static readonly string[] Fbx = { "SM_TK_Ground", "SM_TK_Structure", "SM_TK_Props", "SM_TK_Yard", "SM_TK_KitchenItems" };
    private static readonly string[] BlockoutsToHide = { "House_Blockout", "Roof_Blockout", "Connector_Blockout", "Ground_Blockout" };

    // ---------- M5: สร้าง prefab ----------

    [MenuItem("Tools/Cookverse Thai/M5/Build Thai House Prefab")]
    public static void BuildPrefab()
    {
        // ประกอบใน preview scene แยก ไม่แตะฉากที่เปิดอยู่
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject(InstanceName);
            SceneManager.MoveGameObjectToScene(root, preview);

            foreach (var name in Fbx)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".fbx");
                if (asset == null) { Debug.LogWarning("[ThaiHouse] ไม่พบ " + name + ".fbx"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, preview);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                if (name != "SM_TK_Yard")
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                        StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            }

            AddLights(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
            Debug.Log(ok ? "[ThaiHouse] บันทึก " + PrefabPath : "[ThaiHouse] บันทึก prefab ไม่สำเร็จ");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    // ไฟในบ้าน: ใน Blender ใช้ไฟ area/point ที่ไม่ได้ export มา ห้องใต้หลังคาจึงมืด
    // วางไฟจุดสีอุ่นกลางห้อง (ครัว หอนั่ง ห้องนอน) จากขอบเขตของโครงห้องจริง
    // โหมด Mixed: เห็นผลทันที และ bake lightmap ทีหลังได้ (Window > Rendering > Lighting > Generate Lighting)
    private static void AddLights(Transform root)
    {
        var lights = new GameObject("ThaiHouse_Lights");
        lights.transform.SetParent(root, false);

        var rooms = new (string structure, string label, float intensity)[]
        {
            ("SM_TK_Kitchen_Structure", "Kitchen", 2.2f),
            ("SM_TK_Hall_Structure", "Hall", 2.0f),
            ("SM_TK_Bedroom_Structure", "Bedroom", 1.6f),
        };
        var all = root.GetComponentsInChildren<Transform>(true);
        foreach (var r in rooms)
        {
            var t = all.FirstOrDefault(x => x.name == r.structure);
            if (t == null || !Bounds(t, out var b)) continue;
            float floorY = b.min.y + 1.5f; // พื้นห้องสูงจากดินราว 1.3–1.6 ม.
            var go = new GameObject("Light_" + r.label);
            go.transform.SetParent(lights.transform, false);
            go.transform.position = new Vector3(b.center.x, floorY + 2.2f, b.center.z);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.86f, 0.68f);
            l.intensity = r.intensity;
            l.range = Mathf.Max(b.size.x, b.size.z) * 0.9f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Mixed;
        }
    }

    // ---------- M1: วาง prefab ลงฉาก (ทำครั้งเดียว) ----------

    [MenuItem("Tools/Cookverse Thai/M5/Put Thai House In Scene")]
    public static void Put()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) BuildPrefab();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("[ThaiHouse] สร้าง prefab ไม่ได้"); return; }

        Scene scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        Transform Find(string n) => all.FirstOrDefault(t => t != null && t.name == n);

        // เปิดบ้านจำลองไว้ก่อน (กรณีกดซ้ำ) เพื่อวัดตำแหน่งครัวได้ เดี๋ยวปิดอีกทีด้านล่าง
        foreach (var n in BlockoutsToHide)
        {
            var t = Find(n);
            if (t == null || t.gameObject.activeSelf) continue;
            Undo.RecordObject(t.gameObject, "Put Thai House");
            t.gameObject.SetActive(true);
        }

        foreach (var old in all.Where(t => t != null && (t.name == InstanceName || t.name == "ThaiHouse_Art")).ToArray())
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Transform env = Find("Enivronment") ?? Find("Environment");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(inst, "Put Thai House");
        if (env != null) Undo.SetTransformParent(inst.transform, env, "Put Thai House");
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;

        // เลื่อนให้ครัวจริงตรงกับครัวจำลอง (เฉพาะแกน X/Z) · ค่าเลื่อนเก็บเป็น override ในฉาก ไม่แก้ prefab
        Transform kitchenOld = Find("Kitchen_Blockout");
        Transform kitchenNew = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Kitchen_Structure");
        if (kitchenOld != null && kitchenNew != null && Bounds(kitchenOld, out var bo) && Bounds(kitchenNew, out var bn))
        {
            Vector3 d = bo.center - bn.center;
            d.y = 0f;
            inst.transform.position += d;
            Debug.Log($"[ThaiHouse] เลื่อนบ้าน {d} ให้ครัวตรงกับ Kitchen_Blockout · พื้นครัวจริงสูง 1.6 ม. (บ้านจำลองราว 1 ม.) ต้องยกจุดทำอาหารขึ้น");
        }

        int hidden = 0;
        foreach (var n in BlockoutsToHide)
        {
            var t = Find(n);
            if (t == null || !t.gameObject.activeSelf) continue;
            Undo.RecordObject(t.gameObject, "Put Thai House");
            t.gameObject.SetActive(false);
            hidden++;
        }

        // แสงรอบตัวแบบ 3 สี ให้มุมในร่มไม่ดำสนิท (เป็นค่าของฉาก)
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.67f, 0.75f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.48f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.30f, 0.26f, 0.21f);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = inst;
        Debug.Log($"[ThaiHouse] วางบ้านไทยแล้ว · ปิดบ้านจำลอง {hidden} กลุ่ม (ไม่ได้ลบ เปิดคืนได้)");
    }

    [MenuItem("Tools/Cookverse Thai/M5/Remove Thai House (show blockout again)")]
    public static void Remove()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        foreach (var t in all.Where(t => t != null && (t.name == InstanceName || t.name == "ThaiHouse_Art")).ToArray())
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        foreach (var n in BlockoutsToHide)
        {
            var t = all.FirstOrDefault(x => x != null && x.name == n);
            if (t == null) continue;
            Undo.RecordObject(t.gameObject, "Remove Thai House");
            t.gameObject.SetActive(true);
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static bool Bounds(Transform t, out Bounds b)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        b = default;
        if (rs.Length == 0) return false;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return true;
    }
}
