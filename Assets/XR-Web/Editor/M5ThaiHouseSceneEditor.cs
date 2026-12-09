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
        // ผูกวัสดุให้ FBX ทุกไฟล์ก่อน (รวม FBX ไก่ที่เพิ่งเพิ่ม)
        M5ThaiHouseMaterials.Build();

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

            // ต้นมะพร้าว/กล้วยอยู่ใน FBX พื้น เลยได้ MeshCollider ไปด้วย: ปิดไว้ (ใบไม้หลายพันหน้า หนักและไปขวางผู้เล่น/ไก่)
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "SM_TK_Palms" || t.name == "SM_TK_Bananas"))
                foreach (var c in t.GetComponents<Collider>()) c.enabled = false;

            AddLights(root.transform);
            AddChickens(root.transform, preview);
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

    // ไก่ที่ขยับได้: แทนไก่นิ่ง 7 ตัวใน SM_TK_Yard ด้วย FBX ที่มีท่า (Chicken/SK_Chicken_Hen/Rooster.fbx)
    // ตัวนอกสุ่ม (03, 04, 05, 06, 07) เดินไปจิกไปในลาน · 01, 02 อยู่ในสุ่ม ยืน/จิกอยู่กับที่
    private const string ChickenDir = Folder + "Chicken/";
    private static readonly string[] Walkers = { "03", "04", "05", "06", "07" };   // ทุกตัวนอกสุ่ม เดินไปจิกไป
    private static readonly string[] Roosters = { "01", "03", "07" };
    private const float FeederReach = 0.8f;  // ไก่ที่เริ่มห่างจากกลางถาดไม่เกินนี้ = กำลังกินอยู่
    private const float EatGap = 0.2f;       // ระยะจากขอบถาดถึงกลางตัวไก่ (ก้มจิกแล้วปากถึงถาดพอดี)

    private static void AddChickens(Transform root, Scene preview)
    {
        var hen = AssetDatabase.LoadAssetAtPath<GameObject>(ChickenDir + "SK_Chicken_Hen.fbx");
        var rooster = AssetDatabase.LoadAssetAtPath<GameObject>(ChickenDir + "SK_Chicken_Rooster.fbx");
        if (hen == null || rooster == null) { Debug.LogWarning("[ThaiHouse] ไม่พบ FBX ไก่ใน " + ChickenDir + " ข้ามขั้นไก่"); return; }
        var acHen = ChickenController("AC_Chicken_Hen", ChickenDir + "SK_Chicken_Hen.fbx");
        var acRooster = ChickenController("AC_Chicken_Rooster", ChickenDir + "SK_Chicken_Rooster.fbx");

        var all = root.GetComponentsInChildren<Transform>(true);
        var statics = all.Where(t => t.name.StartsWith("ARM_TK_Chicken_")).ToArray();
        if (statics.Length == 0) { Debug.LogWarning("[ThaiHouse] ไม่พบไก่ ARM_TK_Chicken_* ใน SM_TK_Yard"); return; }

        var group = new GameObject("ThaiHouse_Chickens").transform;
        group.SetParent(root, false);

        // ลานไก่: กล่องครอบไก่ สุ่ม และไข่ ขยายออก 1.2 ม. (Transform เปล่า scale = ขนาด)
        var yardPts = all.Where(t => t.name.StartsWith("ARM_TK_Chicken_") || t.name.StartsWith("SM_TK_SumKai_") || t.name.StartsWith("SM_TK_Egg_"))
                         .Select(t => t.position).ToArray();
        var yb = new Bounds(yardPts[0], Vector3.zero);
        foreach (var p in yardPts) yb.Encapsulate(p);
        yb.Expand(new Vector3(2.4f, 0f, 2.4f));
        var area = new GameObject("ChickenYardArea").transform;
        area.SetParent(group, false);
        area.position = new Vector3(yb.center.x, yb.min.y, yb.center.z);
        area.localScale = new Vector3(yb.size.x, 1f, yb.size.z);

        // สุ่มไก่และถาดอาหาร กันไก่เดินทะลุ: ใส่ BoxCollider ตามขนาด mesh
        foreach (var t in all.Where(t => t.name.StartsWith("SM_TK_SumKai_") || t.name == "SM_TK_ChickenFeeder"))
            if (t.GetComponent<Collider>() == null && t.GetComponent<MeshFilter>() != null) t.gameObject.AddComponent<BoxCollider>();

        // ถาดอาหาร: ใช้จัดไก่ที่กินอยู่รอบถาด
        var feeder = all.FirstOrDefault(t => t.name == "SM_TK_ChickenFeeder");
        Vector3 feederCenter = Vector3.zero;
        float feederRadius = 0f;
        if (feeder != null && feeder.GetComponent<Renderer>() is Renderer fr)
        {
            feederCenter = fr.bounds.center;
            feederRadius = Mathf.Max(fr.bounds.extents.x, fr.bounds.extents.z);
        }
        else feeder = null;

        foreach (var s in statics)
        {
            string id = s.name.Substring("ARM_TK_Chicken_".Length);
            bool isRooster = Roosters.Contains(id);
            // ตัวแม่ถือตำแหน่ง/ทิศ · โมเดล FBX เป็นลูก คงการหมุนของราก FBX ไว้ตามเดิม
            var holder = new GameObject("Chicken_" + id + (isRooster ? "_Rooster" : "_Hen"));
            SceneManager.MoveGameObjectToScene(holder, preview);
            holder.transform.SetParent(group, false);
            holder.transform.position = s.position;
            holder.transform.rotation = Quaternion.Euler(0f, s.eulerAngles.y, 0f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(isRooster ? rooster : hen, preview);
            go.transform.SetParent(holder.transform, false);
            go.transform.localPosition = Vector3.zero;
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = isRooster ? acRooster : acHen;
            anim.applyRootMotion = false;
            // ไก่ที่เริ่มอยู่ข้างถาดอาหาร: จัดให้ยืนรอบขอบถาด หันหัวเข้าหาถาด ไม่ทับถาดและไม่ทับกัน
            // (แก้แค่ตำแหน่งเริ่ม ไม่เปลี่ยนการเดิน)
            if (feeder != null)
            {
                Vector3 d = holder.transform.position - feederCenter;
                d.y = 0f;
                if (d.magnitude < FeederReach && d.sqrMagnitude > 1e-6f)
                {
                    Vector3 p = feederCenter + d.normalized * (feederRadius + EatGap);
                    p.y = holder.transform.position.y;
                    holder.transform.position = p;
                    Vector3 toFeeder = feederCenter - p;
                    toFeeder.y = 0f;
                    holder.transform.rotation = Quaternion.LookRotation(toFeeder.normalized, Vector3.up);
                }
            }

            var walk = holder.AddComponent<ChickenWalk>();
            walk.animator = anim;
            walk.yardArea = area;
            walk.walker = Walkers.Contains(id);
            s.gameObject.SetActive(false); // ซ่อนไก่นิ่งตัวเดิม
        }
    }

    // Animator Controller ต่อตัว (คลิปของตัวผู้/ตัวเมียอ้างชื่อ armature ต่างกัน เลยใช้ controller แยก)
    // Speed (float): Idle ↔ Walk · Peck (trigger): ก้มจิกแล้วกลับ Idle
    private static RuntimeAnimatorController ChickenController(string name, string fbxPath)
    {
        string path = ChickenDir + name + ".controller";
        var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n) ?? clips.FirstOrDefault(c => c.name.Contains(n));
        var idle = Clip("Idle"); var walk = Clip("Walk"); var peck = Clip("Peck");

        AssetDatabase.DeleteAsset(path);
        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Peck", AnimatorControllerParameterType.Trigger);
        var sm = ac.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
        var sWalk = sm.AddState("Walk"); sWalk.motion = walk;
        var sPeck = sm.AddState("Peck"); sPeck.motion = peck;
        sm.defaultState = sIdle;

        var t1 = sIdle.AddTransition(sWalk); t1.hasExitTime = false; t1.duration = 0.15f;
        t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.05f, "Speed");
        var t2 = sWalk.AddTransition(sIdle); t2.hasExitTime = false; t2.duration = 0.15f;
        t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.05f, "Speed");
        var t3 = sIdle.AddTransition(sPeck); t3.hasExitTime = false; t3.duration = 0.1f;
        t3.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Peck");
        var t4 = sPeck.AddTransition(sIdle); t4.hasExitTime = true; t4.exitTime = 0.95f; t4.duration = 0.15f;
        if (idle == null || walk == null || peck == null) Debug.LogWarning($"[ThaiHouse] คลิปไก่ไม่ครบใน {fbxPath} (Idle {idle != null}, Walk {walk != null}, Peck {peck != null})");
        AssetDatabase.SaveAssets();
        return ac;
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

        // หมุนให้หน้าบ้าน (บันไดหน้า) หันทางเดียวกับ Front_Stairs ของบ้านจำลอง ปัดเป็นทีละ 90°
        Transform houseOld = Find("House_Blockout");
        Transform stairsOld = Find("Front_Stairs");
        Transform structNew = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Structure");
        Transform stairsNew = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Stairs");
        if (houseOld != null && stairsOld != null && structNew != null && stairsNew != null &&
            Bounds(houseOld, out var ho) && Bounds(stairsOld, out var so) && Bounds(structNew, out var hn) && Bounds(stairsNew, out var sn))
        {
            Vector3 dirOld = so.center - ho.center; dirOld.y = 0f;
            Vector3 dirNew = sn.center - hn.center; dirNew.y = 0f;
            if (dirOld.sqrMagnitude > 1e-4f && dirNew.sqrMagnitude > 1e-4f)
            {
                float angle = Mathf.Round(Vector3.SignedAngle(dirNew, dirOld, Vector3.up) / 90f) * 90f;
                inst.transform.rotation = Quaternion.AngleAxis(angle, Vector3.up) * inst.transform.rotation;
                Debug.Log($"[ThaiHouse] หมุนบ้าน {angle}° ให้หน้าบ้านหันทางเดียวกับบ้านจำลอง");
            }
        }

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
