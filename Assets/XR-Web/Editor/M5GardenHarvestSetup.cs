using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// สวนเรือนครัวใหม่ (SM_KH_Yard จาก Blender) ให้เก็บผักได้จริง · ใช้กับฉากที่กด Swap Scene To KitchenHut แล้ว
// 1) ผัก SM_TK_Pick_<ชนิด>_NN 44 ชิ้น: ใส่ IngredientIdentity + Rigidbody + Collider + XRGrabInteractable
//    + GardenPickPhysics (ปล่อยแล้วตก) + GardenPickPull (ต้องดึงเกินระยะถึงหลุด ระยะ/ทิศตามชนิดผัก)
//    + โมเดลแบบเตรียมแล้ว (ทุบ/ตำ/หั่น) จาก KitchenHut/Garden/SM_TK_Ing_*.fbx
// 2) ตะกร้าไม้ไผ่สาน SM_TK_HarvestBasket ข้างป้าแสง (จุด EMPTY_KH_BasketSpot) ซ่อนไว้จนรับภารกิจ (MissionBasketReveal)
// 3) ป้าแสงยืนบนชานล่าง (EMPTY_KH_AuntSpot หันไปทาง EMPTY_KH_AuntLook) + ย้ายกล่องรับภารกิจไปหน้าป้า
// 4) ปิด (ไม่ลบ) แปลงผักเดิม Garden_Blockout และตะกร้ากล่องเดิม GardenBasket
// กดซ้ำได้: ตั้งค่าเดิมทับ ไม่สร้างซ้ำ
public static class M5GardenHarvestSetup
{
    private const string GardenDir = "Assets/XR-Web/Art/KitchenHut/Garden/";
    private const string SpotName = "HarvestBasketSpot";
    private const string AuntPrefab = "Assets/Gameplay/Characters/AuntSaeng/AuntSaeng.prefab";

    private class Kind
    {
        public string id, legacy, nameTh, prepared;
        public float pull;
        public GardenPickPull.PullMode mode;
        public bool dirt;
        public Kind(string id, string legacy, string nameTh, float pull, GardenPickPull.PullMode mode, bool dirt, string prepared)
        { this.id = id; this.legacy = legacy; this.nameTh = nameTh; this.pull = pull; this.mode = mode; this.dirt = dirt; this.prepared = prepared; }
    }

    // ตาราง "วิธีเก็บผัก" ใน Docs/Planning/Gameplay/MENU_LIST_AND_GARDEN.md
    private static readonly Dictionary<string, Kind> Kinds = new()
    {
        { "Krapow",     new Kind("krapow_leaf",      "Krapow",     "ใบกะเพรา", 0.03f, GardenPickPull.PullMode.Any,  false, "SM_TK_Ing_Krapow_Leaves") },
        { "Coriander",  new Kind("coriander",        "Coriander",  "ผักชี",     0.03f, GardenPickPull.PullMode.Any,  false, "SM_TK_Ing_Coriander_Chopped") },
        { "Chili",      new Kind("chili",            "Chili",      "พริก",      0.03f, GardenPickPull.PullMode.Any,  false, "SM_TK_Ing_Chili_Pounded") },
        { "Lime",       new Kind("lime",             "Lime",       "มะนาว",     0.06f, GardenPickPull.PullMode.Any,  false, "SM_TK_Ing_Lime_Halves") },
        { "KaffirLeaf", new Kind("kaffir_lime_leaf", "KaffirLeaf", "ใบมะกรูด",  0.06f, GardenPickPull.PullMode.Any,  false, "SM_TK_Ing_KaffirLeaf_Torn") },
        { "Lemongrass", new Kind("lemongrass",       "Lemongrass", "ตะไคร้",    0.10f, GardenPickPull.PullMode.Up,   true,  "SM_TK_Ing_Lemongrass_Bruised") },
        { "Galangal",   new Kind("galangal",         "Galangal",   "ข่า",       0.10f, GardenPickPull.PullMode.Up,   true,  "SM_TK_Ing_Galangal_Sliced") },
        { "Luffa",      new Kind("luffa",            "Luffa",      "บวบ",       0.08f, GardenPickPull.PullMode.Down, false, "SM_TK_Ing_Luffa_Sliced") },
    };
    private static readonly Regex PickName = new(@"^SM_TK_Pick_([A-Za-z]+)_\d+$");

    [MenuItem("Tools/Cookverse Thai/M5/Setup Garden Harvest (KitchenHut)")]
    public static void Setup()
    {
        M5KitchenHutMaterials.Build();
        var scene = EditorSceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
        var log = new List<string>();

        Transform yard = Find("SM_KH_Yard");
        if (yard == null) { Debug.LogWarning("[สวน] ไม่พบ SM_KH_Yard ในฉาก · กด M5/Swap Scene To KitchenHut ก่อน"); return; }

        SetupPicks(yard, log);
        SetupBasket(Find, log);
        PlaceAunt(Find, log);

        foreach (var n in new[] { "Garden_Blockout", "GardenBasket" })
        {
            var t = Find(n);
            if (t == null || !t.gameObject.activeSelf) continue;
            Undo.RecordObject(t.gameObject, "Garden Harvest");
            t.gameObject.SetActive(false);
            log.Add("ปิด " + n + " (ของเดิม ไม่ได้ลบ)");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[สวน] ตั้งค่าเสร็จ · กด Ctrl/Cmd+S เพื่อบันทึกฉาก\n- " + string.Join("\n- ", log));
    }

    // ---------- 1) ผักที่เก็บได้ ----------
    private static void SetupPicks(Transform yard, List<string> log)
    {
        var counts = new Dictionary<string, int>();
        foreach (Transform t in yard.GetComponentsInChildren<Transform>(true))
        {
            var m = PickName.Match(t.name);
            if (!m.Success || !Kinds.TryGetValue(m.Groups[1].Value, out Kind k)) continue;
            // พริกที่เก็บได้อยู่ในกระบะยกสูง (SM_TK_Garden_RaisedPlants) · พวงพริกในแปลงดินเป็นของตกแต่ง
            if (k.legacy == "Chili" && (t.parent == null || t.parent.name != "SM_TK_Garden_RaisedPlants")) { Strip(t.gameObject); continue; }
            var go = t.gameObject;
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            var rb = Get<Rigidbody>(go);
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.mass = 0.1f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var box = Get<BoxCollider>(go);
            Bounds b = mf.sharedMesh.bounds;
            if (k.legacy == "Lemongrass")
            {
                // จับที่โคนต้น ไม่ใช่กลุ่มใบที่แผ่กว้าง 60 ซม.
                box.center = new Vector3(0f, 0.13f, 0f);
                box.size = new Vector3(0.05f, 0.26f, 0.05f);
            }
            else
            {
                // ใหญ่พอให้จับง่าย (อย่างน้อย 5 ซม.) แต่ไม่เกิน 30 ซม. ไม่บังผักข้าง ๆ
                Vector3 s = b.size;
                box.size = new Vector3(Mathf.Clamp(s.x, 0.05f, 0.3f), Mathf.Clamp(s.y, 0.05f, 0.3f), Mathf.Clamp(s.z, 0.05f, 0.3f));
                box.center = b.center;
            }

            var grab = Get<XRGrabInteractable>(go);
            grab.useDynamicAttach = true;
            grab.throwOnDetach = false;

            if (go.GetComponent<GardenPickPhysics>() == null) Undo.AddComponent<GardenPickPhysics>(go);
            var pull = Get<GardenPickPull>(go);
            pull.Configure(k.pull, k.mode, k.dirt);
            EditorUtility.SetDirty(pull);

            var ing = Get<IngredientIdentity>(go);
            var so = new SerializedObject(ing);
            so.FindProperty("ingredientId").stringValue = k.id;
            so.FindProperty("legacyPrefabName").stringValue = k.legacy;
            so.FindProperty("displayNameThai").stringValue = k.nameTh;
            so.FindProperty("preparedPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(GardenDir + k.prepared + ".fbx");
            so.ApplyModifiedProperties();

            counts[k.nameTh] = counts.TryGetValue(k.nameTh, out int c) ? c + 1 : 1;
        }
        log.Add("ผักเก็บได้ " + counts.Values.Sum() + " ชิ้น: " + string.Join(" · ", counts.Select(kv => kv.Key + " " + kv.Value)));
    }

    // ---------- 2) ตะกร้าไม้ไผ่สาน ----------
    private static void SetupBasket(System.Func<string, Transform> Find, List<string> log)
    {
        Transform mark = Find("EMPTY_KH_BasketSpot");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(GardenDir + "SM_TK_HarvestBasket.fbx");
        if (mark == null || asset == null) { log.Add("ไม่พบ EMPTY_KH_BasketSpot หรือ SM_TK_HarvestBasket.fbx ไม่ได้วางตะกร้า"); return; }

        Transform old = Find(SpotName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var spot = new GameObject(SpotName);
        Undo.RegisterCreatedObjectUndo(spot, "Garden Harvest");
        spot.transform.SetPositionAndRotation(mark.position + Vector3.up * 0.005f, mark.rotation);

        var basket = (GameObject)PrefabUtility.InstantiatePrefab(asset, spot.scene);
        basket.name = "HarvestBasket";
        basket.transform.SetParent(spot.transform, false);

        // ผนังตะกร้า: กล่องบาง 8 ด้านรอบวง (ของในตะกร้าไม่ทะลุ) + ก้น + หูหิ้ว
        var root = new GameObject("Colliders").transform;
        root.SetParent(basket.transform, false);
        AddBox(root, "Bottom", new Vector3(0, 0.012f, 0), new Vector3(0.24f, 0.024f, 0.24f), 0f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f;
            Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
            AddBox(root, "Wall_" + i, dir * 0.158f + Vector3.up * 0.11f, new Vector3(0.135f, 0.2f, 0.012f), a);
        }
        AddBox(root, "Handle", new Vector3(0, 0.425f, 0), new Vector3(0.08f, 0.03f, 0.035f), 0f);

        var insideGo = new GameObject("Inside");
        insideGo.transform.SetParent(basket.transform, false);
        var inside = insideGo.AddComponent<BoxCollider>();
        inside.isTrigger = true;
        inside.center = new Vector3(0, 0.11f, 0);
        inside.size = new Vector3(0.27f, 0.18f, 0.27f);

        var rb = basket.AddComponent<Rigidbody>();
        rb.mass = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var grab = basket.AddComponent<XRGrabInteractable>();
        grab.throwOnDetach = false;
        Transform grip = basket.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SOCKET_TK_HarvestBasket_Grip");
        if (grip != null) grab.attachTransform = grip;     // ถือที่หูหิ้ว ตะกร้าห้อยลงจากมือ
        else grab.useDynamicAttach = true;

        var ib = basket.AddComponent<IngredientBasket>();
        var so = new SerializedObject(ib);
        so.FindProperty("inside").objectReferenceValue = inside;
        so.ApplyModifiedPropertiesWithoutUndo();

        var reveal = spot.AddComponent<MissionBasketReveal>();
        var rso = new SerializedObject(reveal);
        rso.FindProperty("basket").objectReferenceValue = basket;
        rso.FindProperty("objectiveManager").objectReferenceValue = Object.FindFirstObjectByType<ObjectiveManager>(FindObjectsInactive.Include);
        rso.ApplyModifiedPropertiesWithoutUndo();
        basket.SetActive(false);    // โผล่ตอนรับภารกิจ

        Vector3 p = spot.transform.position;
        log.Add($"ตะกร้าไม้ไผ่สานข้างป้า ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) · ซ่อนจนรับภารกิจ");
    }

    // ล้างของที่เคยใส่ผิดชิ้น (กดเมนูรอบแรกใส่ให้พริกตกแต่งด้วย)
    private static void Strip(GameObject g)
    {
        foreach (var c in new Component[] { g.GetComponent<GardenPickPull>(), g.GetComponent<GardenPickPhysics>(), g.GetComponent<IngredientIdentity>(),
                                            g.GetComponent<XRGrabInteractable>(), g.GetComponent<BoxCollider>(), g.GetComponent<Rigidbody>() })
            if (c != null) Undo.DestroyObjectImmediate(c);
    }

    private static T Get<T>(GameObject g) where T : Component
    {
        var c = g.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(g);
    }

    private static void AddBox(Transform parent, string name, Vector3 center, Vector3 size, float yaw)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        go.AddComponent<BoxCollider>().size = size;
    }

    // ---------- 3) ป้าแสงบนชาน ----------
    private static void PlaceAunt(System.Func<string, Transform> Find, List<string> log)
    {
        Transform spot = Find("EMPTY_KH_AuntSpot"), look = Find("EMPTY_KH_AuntLook"), aunt = Find("AuntSaeng");
        if (spot == null || look == null) { log.Add("ไม่พบจุด EMPTY_KH_AuntSpot ไม่ได้ย้ายป้า"); return; }
        if (aunt == null)
        {
            // ฉากทดสอบบ้าน (ThaiHouse_Test) ไม่มีป้า: วาง prefab ป้าแสงไว้ดูตำแหน่ง (มีแค่ท่าทาง ไม่มีระบบภารกิจ)
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuntPrefab);
            if (prefab == null) { log.Add("ไม่พบ " + AuntPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, spot.gameObject.scene);
            go.name = "AuntSaeng";
            Undo.RegisterCreatedObjectUndo(go, "Garden Harvest");
            aunt = go.transform;
            log.Add("ฉากนี้ไม่มีป้าแสง: วาง prefab ป้าไว้ให้ดูตำแหน่ง");
        }

        Vector3 fwd = look.position - spot.position; fwd.y = 0f; fwd.Normalize();
        Undo.RecordObject(aunt, "Garden Harvest");
        aunt.SetPositionAndRotation(spot.position, Quaternion.LookRotation(fwd, Vector3.up));

        var zone = Object.FindObjectsByType<MissionInteractionZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (zone != null)
        {
            Undo.RecordObject(zone.transform, "Garden Harvest");
            zone.transform.position = spot.position + fwd * 0.9f;
            zone.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
        }
        log.Add($"ป้าแสงยืนบนชานล่าง ({spot.position.x:0.00}, {spot.position.y:0.00}, {spot.position.z:0.00})" + (zone != null ? " · กล่องรับภารกิจอยู่หน้าป้า 0.9 ม." : " · ไม่พบ MissionInteractionZone"));
    }
}
