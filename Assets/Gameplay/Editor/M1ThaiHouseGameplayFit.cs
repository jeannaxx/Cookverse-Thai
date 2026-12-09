using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// จัดฉาก GameplayTest_M1 ให้เล่นผัดกะเพราได้ในบ้านไทยจริง (ThaiHouse.prefab ต้องวางในฉากแล้ว: เมนู M5 > Put Thai House In Scene)
// 1) สวน: ใช้แปลงผักเดิม (Garden_Blockout) แต่เหลือแค่พริกกับกะเพรา (ภารกิจขั้น "เก็บใบกะเพราและพริกจากสวน" ใช้แค่ 2 อย่างนี้)
//    ซ่อน (ไม่ลบ) มะนาว ตะไคร้ ผักชี กล่องผัก ผักอื่น ๆ และส่วนขยายสวน แล้วย้ายแปลงไปที่ EMPTY_GardenZone ของบ้านจริง
// 2) ครัว: ยก GameplaySystems (จุดล้าง/หั่น/เตา/เสิร์ฟ วัตถุดิบ และ UI) ขึ้นจากพื้นบ้านจำลองไปอยู่บนพื้นครัวจริง (~1.6 ม.)
//    ป้าแสงยืนลานหน้าบ้าน: วางเท้ากลับลงพื้นดิน
// 3) บันไดหน้าบ้าน: ทางลาดล่องหน (BoxCollider) จากพื้นดินขึ้นชาน ให้เดินด้วยจอยขึ้นได้ (ภาพบันไดเหมือนเดิม)
// 4) ตะกร้าเก็บผัก (IngredientBasket) ข้างตีนบันได: เก็บกะเพรา+พริกใส่ตะกร้า ถือขึ้นครัวรอบเดียว
// กดซ้ำได้ (คำนวณจากตำแหน่งปัจจุบัน ไม่ยกซ้ำสองรอบ) · Undo ได้ (Cmd+Z)
public static class M1ThaiHouseGameplayFit
{
    private static readonly string[] KeepGarden = { "Chili", "KrapowPicks", "ChiliPlants", "KrapowPlants", "RaisedBeds" };
    private const string FitMarker = "ThaiHouseFit_Marker";
    private const string RampName = "ThaiHouse_StairsRamp";

    [MenuItem("Tools/Cookverse Thai/M1/Fit Gameplay To Thai House (Chili + Krapow)")]
    public static void Fit()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        Transform Find(string n) => all.FirstOrDefault(t => t != null && t.name == n);

        Transform house = Find("ThaiHouse");
        if (house == null) { Debug.LogError("[Fit] ไม่พบ ThaiHouse ในฉาก: กด Tools > Cookverse Thai > M5 > Put Thai House In Scene ก่อน"); return; }
        var log = new List<string>();
        Physics.SyncTransforms();   // ให้ raycast ใน Edit mode เห็น collider ตามตำแหน่งล่าสุด

        FitGarden(Find, house, log);
        FitKitchen(Find, house, log);
        GroundOutdoorNpcs(Find, log);
        BuildStairsRamp(house, log);
        Physics.SyncTransforms();
        PlaceGardenBasket(Find, house, log);
        PlacePlayerSpawn(house, log);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Fit] " + string.Join(" · ", log));
    }

    // ---------- 1) สวน ----------
    private static void FitGarden(System.Func<string, Transform> Find, Transform house, List<string> log)
    {
        Transform garden = Find("Garden_Blockout");
        if (garden == null) { log.Add("ไม่พบ Garden_Blockout"); return; }

        int hidden = 0;
        foreach (Transform c in garden)
        {
            bool keep = KeepGarden.Contains(c.name);
            if (c.gameObject.activeSelf != keep)
            {
                Undo.RecordObject(c.gameObject, "Fit Gameplay");
                c.gameObject.SetActive(keep);
                if (!keep) hidden++;
            }
        }
        log.Add($"สวนเหลือพริก+กะเพรา (ซ่อน {hidden} กลุ่ม)");

        // ผักที่เด็ดได้: ปล่อยมือแล้วตกตามแรงโน้มถ่วง (ใส่ตะกร้าได้)
        int added = 0;
        foreach (var ing in garden.GetComponentsInChildren<IngredientIdentity>(true))
        {
            if (ing.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() == null) continue;
            if (ing.GetComponent<GardenPickPhysics>() != null) continue;
            Undo.AddComponent<GardenPickPhysics>(ing.gameObject);
            added++;
        }
        if (added > 0) log.Add($"ผักที่เด็ดได้ {added} ชิ้น ปล่อยแล้วตกลงพื้น/ตะกร้า");

        Transform zone = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "EMPTY_GardenZone");
        var keepRenderers = KeepGarden.Select(n => garden.Find(n)).Where(t => t != null)
                                      .SelectMany(t => t.GetComponentsInChildren<Renderer>()).ToArray();
        if (zone == null || keepRenderers.Length == 0) { log.Add("ไม่พบ EMPTY_GardenZone ไม่ได้ย้ายแปลง"); return; }

        var b = keepRenderers[0].bounds;
        foreach (var r in keepRenderers) b.Encapsulate(r.bounds);
        Vector3 d = zone.position - b.center;
        d.y = 0f;   // แปลงตั้งบนพื้นดินอยู่แล้ว
        Undo.RecordObject(garden, "Fit Gameplay");
        garden.position += d;
        log.Add($"ย้ายแปลงไปที่สวนของบ้านจริง ({d.x:0.0}, {d.z:0.0})");
    }

    // ---------- 2) ครัว ----------
    private static void FitKitchen(System.Func<string, Transform> Find, Transform house, List<string> log)
    {
        Transform systems = Find("GameplaySystems");
        Transform oldFloor = Find("HouseFloor");
        Transform kitchen = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Kitchen_Structure");
        if (systems == null || oldFloor == null || kitchen == null) { log.Add("ไม่พบ GameplaySystems/HouseFloor/SM_TK_Kitchen_Structure ไม่ได้ยกครัว"); return; }

        // พื้นบ้านจำลอง (ซ่อนอยู่: เปิดชั่วคราวเพื่อวัด)
        var hiddenParents = new List<GameObject>();
        for (var t = oldFloor; t != null; t = t.parent)
            if (!t.gameObject.activeSelf) { hiddenParents.Add(t.gameObject); t.gameObject.SetActive(true); }
        float oldTop = oldFloor.GetComponentsInChildren<Renderer>().Select(r => r.bounds.max.y).DefaultIfEmpty(1f).Max();
        foreach (var g in hiddenParents) g.SetActive(false);

        // พื้นครัวจริง: ยิง ray ลงที่กลางครัว เริ่มต่ำกว่าเพดาน
        Bounds kb = Bounds(kitchen);
        float newTop = FloorAt(new Vector3(kb.center.x, 0f, kb.center.z), house, 3.0f) ?? 1.6f;

        // ยกเท่าที่ขาด (เก็บค่าที่ยกไปแล้วไว้ใน marker เพื่อกดซ้ำได้)
        Transform marker = Find(FitMarker);
        float applied = marker != null ? marker.localPosition.y : 0f;
        float want = newTop - oldTop;
        float delta = want - applied;
        if (Mathf.Abs(delta) > 0.001f)
        {
            Undo.RecordObject(systems, "Fit Gameplay");
            systems.position += Vector3.up * delta;
        }
        if (marker == null)
        {
            marker = new GameObject(FitMarker).transform;
            Undo.RegisterCreatedObjectUndo(marker.gameObject, "Fit Gameplay");
            marker.gameObject.hideFlags = HideFlags.None;
        }
        Undo.RecordObject(marker, "Fit Gameplay");
        marker.localPosition = new Vector3(0f, want, 0f);   // y = ระยะที่ยกครัวไปแล้วทั้งหมด
        log.Add($"ยกจุดทำอาหาร/วัตถุดิบ/ป้า {want:0.00} ม. (พื้นจำลอง {oldTop:0.00} → พื้นครัวจริง {newTop:0.00})");
    }

    // ---------- 2b) ป้าแสงยืนอยู่ลานหน้าบ้าน (ไม่ได้อยู่ในครัว): หลังยกครัวต้องวางเท้ากลับลงพื้น ----------
    private static readonly string[] OutdoorNpcs = { "AuntSaeng" };

    private static void GroundOutdoorNpcs(System.Func<string, Transform> Find, List<string> log)
    {
        Physics.SyncTransforms();
        foreach (string n in OutdoorNpcs)
        {
            Transform npc = Find(n);
            if (npc == null) continue;
            // ยิงจากระดับเอว ลงหาพื้นที่สูงที่สุดใต้เท้า (ไม่นับ collider ของตัวป้าเอง)
            Vector3 o = npc.position + Vector3.up * 0.8f;
            float? ground = null;
            foreach (var h in Physics.RaycastAll(o, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(npc)) continue;
                if (ground == null || h.point.y > ground) ground = h.point.y;
            }
            if (ground == null) { log.Add($"{n}: ไม่เจอพื้น"); continue; }
            float dy = ground.Value - npc.position.y;
            if (Mathf.Abs(dy) < 0.005f) continue;
            Undo.RecordObject(npc, "Fit Gameplay");
            npc.position += Vector3.up * dy;
            log.Add($"{n} วางลงพื้น ({dy:+0.00;-0.00} ม.)");
        }

        // กล่องตรวจ "ผู้เล่นเข้าใกล้ป้า" (MissionInteractionZone) ต้องอยู่ระดับเดียวกับป้า ไม่งั้นป้าไม่ให้ภารกิจ
        Transform aunt = Find("AuntSaeng");
        var zone = Object.FindObjectsByType<MissionInteractionZone>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (aunt != null && zone != null && zone.GetComponent<BoxCollider>() is BoxCollider box)
        {
            // กล่องต้องครอบตัวป้า (เดิมอยู่ที่จุด NPC ในครัวจำลอง ห่างตัวป้าหลายเมตร) เยื้องมาหน้าป้า 0.6 ม.
            // ก้นกล่องต่ำกว่าเท้าป้า 0.2 ม. (กล่องสูง 2 ม. ครอบตัวผู้เล่นทั้งตัว)
            Vector3 fwd = aunt.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            float halfH = box.size.y * zone.transform.lossyScale.y * 0.5f;
            Vector3 centerWorld = aunt.position + fwd * 0.6f + Vector3.up * (halfH - 0.2f);
            Vector3 offset = zone.transform.TransformPoint(box.center) - zone.transform.position;
            Undo.RecordObject(zone.transform, "Fit Gameplay");
            zone.transform.position = centerWorld - offset;
            log.Add($"กล่องคุยกับป้าย้ายมาครอบตัวป้า ({centerWorld.x:0.0}, {centerWorld.y:0.00}, {centerWorld.z:0.0})");
        }
    }

    // ---------- 3) ทางลาดบันไดหน้าบ้าน ----------
    private static void BuildStairsRamp(Transform house, List<string> log)
    {
        Transform stairs = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Stairs");
        Transform structure = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Structure");
        if (stairs == null || structure == null) { log.Add("ไม่พบบันได ไม่ได้ทำทางลาด"); return; }

        var old = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == RampName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Bounds sb = Bounds(stairs);
        Bounds hb = Bounds(structure);
        // ทิศบันได: จากกลางบ้านไปหาบันได ปัดเป็นแกนหลัก (บ้านหมุนทีละ 90°)
        Vector3 outDir = sb.center - hb.center; outDir.y = 0f;
        outDir = Mathf.Abs(outDir.x) > Mathf.Abs(outDir.z) ? new Vector3(Mathf.Sign(outDir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(outDir.z));
        Vector3 side = Vector3.Cross(Vector3.up, outDir);

        float half = Vector3.Dot(sb.extents, new Vector3(Mathf.Abs(outDir.x), 0, Mathf.Abs(outDir.z)));
        float width = Mathf.Abs(Vector3.Dot(sb.size, side)) * 0.8f;
        Vector3 c = new Vector3(sb.center.x, 0f, sb.center.z);
        Vector3 top = c - outDir * half;              // ขอบบน (ชิดชาน)
        float topY = FloorAt(top - outDir * 0.3f, house, 2.5f) ?? 1.3f;
        Vector3 bottom = c + outDir * (half + 0.8f);  // ยื่นออกหน้าขั้นล่างให้ลาดน้อยลง
        top.y = topY; bottom.y = 0f;

        var go = new GameObject(RampName);
        Undo.RegisterCreatedObjectUndo(go, "Fit Gameplay");
        go.transform.SetParent(house, true);
        Vector3 along = top - bottom;
        go.transform.position = (top + bottom) * 0.5f - Vector3.up * 0.05f + (-outDir) * 0.125f;
        go.transform.rotation = Quaternion.LookRotation(along.normalized, Vector3.up);
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(width, 0.1f, along.magnitude + 0.25f);   // ซ้อนเข้าชานเล็กน้อย ไม่ให้มีร่อง
        log.Add($"ทางลาดบันได ชัน {Vector3.Angle(along, new Vector3(along.x, 0, along.z)):0}°");
    }

    // ---------- 5) จุดเกิดผู้เล่น: ลานโล่งหน้าบันได หันหน้าเข้าบ้าน ----------
    // เดิม XR Origin อยู่ที่บันได/ทางลาดของบ้านใหม่ (ตัวผู้เล่นเกิดซ้อนใน collider → เดินไม่ได้)
    private static void PlacePlayerSpawn(Transform house, List<string> log)
    {
        var origin = Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        Transform stairs = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Stairs");
        Transform structure = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Structure");
        if (origin == null || stairs == null || structure == null) { log.Add("ไม่ได้ย้ายจุดเกิด"); return; }

        Bounds sb = Bounds(stairs), hb = Bounds(structure);
        Vector3 outDir = sb.center - hb.center; outDir.y = 0f;
        outDir = Mathf.Abs(outDir.x) > Mathf.Abs(outDir.z) ? new Vector3(Mathf.Sign(outDir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(outDir.z));
        float half = Vector3.Dot(sb.extents, new Vector3(Mathf.Abs(outDir.x), 0, Mathf.Abs(outDir.z)));
        Vector3 c = new Vector3(sb.center.x, 0f, sb.center.z);

        Physics.SyncTransforms();
        Vector3 spot = c + outDir * (half + 2.5f);
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = c + outDir * (half + 2.5f + i * 0.5f);
            p.y = FloorAt(p, house, 1.0f) ?? 0f;
            // ตัวผู้เล่นสูง ~1.7 ม. รัศมี 0.3 ม. ต้องไม่ชนอะไร (ไม่นับ trigger และตัวผู้เล่นเอง)
            bool blocked = Physics.OverlapCapsule(p + Vector3.up * 0.35f, p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)
                                  .Any(col => !col.transform.IsChildOf(origin.transform));
            spot = p;
            if (!blocked) break;
        }

        Undo.RecordObject(origin.transform, "Fit Gameplay");
        origin.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-outDir, Vector3.up));
        log.Add($"จุดเกิดผู้เล่นย้ายมาลานหน้าบันได ({spot.x:0.0}, {spot.y:0.00}, {spot.z:0.0})");
    }

    // ---------- 4) ตะกร้าเก็บผัก ตีนบันได ----------
    private const string BasketName = "GardenBasket";
    private const string BasketMatPath = "Assets/Gameplay/Prefabs/Stations/M1_Basket_Wicker.mat";

    private static void PlaceGardenBasket(System.Func<string, Transform> Find, Transform house, List<string> log)
    {
        Transform stairs = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Stairs");
        Transform structure = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SM_TK_Structure");
        if (stairs == null || structure == null) { log.Add("ไม่พบบันได ไม่ได้วางตะกร้า"); return; }

        Transform old = Find(BasketName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        Bounds sb = Bounds(stairs), hb = Bounds(structure);
        Vector3 outDir = sb.center - hb.center; outDir.y = 0f;
        outDir = Mathf.Abs(outDir.x) > Mathf.Abs(outDir.z) ? new Vector3(Mathf.Sign(outDir.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(outDir.z));
        Vector3 side = Vector3.Cross(Vector3.up, outDir);
        float half = Vector3.Dot(sb.extents, new Vector3(Mathf.Abs(outDir.x), 0, Mathf.Abs(outDir.z)));
        float halfW = Mathf.Abs(Vector3.Dot(sb.extents, side));

        // หน้าขั้นล่างสุด เยื้องไปข้างหนึ่ง 0.8 ม. (บันไดกว้าง ~4 ม. ยังเดินผ่านได้) เห็นชัดตอนเดินลงบันได
        Vector3 p = new Vector3(sb.center.x, 0f, sb.center.z) + outDir * (half + 0.5f) + side * 0.8f;
        p.y = FloorAt(p, house, 1.0f) ?? 0f;

        var root = new GameObject(BasketName);
        Undo.RegisterCreatedObjectUndo(root, "Fit Gameplay");
        Transform garden = Find("Garden_Blockout");
        if (garden != null && garden.parent != null) root.transform.SetParent(garden.parent, true);
        root.transform.SetPositionAndRotation(p + Vector3.up * 0.005f, Quaternion.LookRotation(side, Vector3.up));

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(BasketMatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M1_Basket_Wicker" };
            mat.SetColor("_BaseColor", new Color(0.58f, 0.40f, 0.20f));
            mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, BasketMatPath);
        }

        // ตะกร้า 40 x 28 x 15 ซม. + หูหิ้ว
        const float W = 0.40f, D = 0.28f, H = 0.15f, T = 0.015f;
        Part(root.transform, "Base", new Vector3(0, T / 2, 0), new Vector3(W, T, D), mat);
        Part(root.transform, "Wall_Front", new Vector3(0, H / 2, D / 2 - T / 2), new Vector3(W, H, T), mat);
        Part(root.transform, "Wall_Back", new Vector3(0, H / 2, -D / 2 + T / 2), new Vector3(W, H, T), mat);
        Part(root.transform, "Wall_Left", new Vector3(-W / 2 + T / 2, H / 2, 0), new Vector3(T, H, D), mat);
        Part(root.transform, "Wall_Right", new Vector3(W / 2 - T / 2, H / 2, 0), new Vector3(T, H, D), mat);
        Part(root.transform, "Handle_L", new Vector3(-W / 2 + T, H + 0.07f, 0), new Vector3(T, 0.14f, 0.025f), mat, collider: false);
        Part(root.transform, "Handle_R", new Vector3(W / 2 - T, H + 0.07f, 0), new Vector3(T, 0.14f, 0.025f), mat, collider: false);
        Part(root.transform, "Handle_Top", new Vector3(0, H + 0.14f, 0), new Vector3(W - T, 0.02f, 0.03f), mat);

        var insideGo = new GameObject("Inside");
        insideGo.transform.SetParent(root.transform, false);
        var inside = insideGo.AddComponent<BoxCollider>();
        inside.isTrigger = true;
        inside.center = new Vector3(0, H / 2 + 0.02f, 0);
        inside.size = new Vector3(W - 2 * T, H + 0.04f, D - 2 * T);

        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var grab = root.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        grab.throwOnDetach = false;
        grab.useDynamicAttach = true;   // จับตรงไหนก็ถือตรงนั้น (หูหิ้ว/ขอบตะกร้า)

        var basket = root.AddComponent<IngredientBasket>();
        var so = new SerializedObject(basket);
        so.FindProperty("inside").objectReferenceValue = inside;
        so.ApplyModifiedPropertiesWithoutUndo();

        log.Add($"วางตะกร้าเก็บผักที่ตีนบันได ({p.x:0.0}, {p.y:0.00}, {p.z:0.0})");
    }

    private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    // พื้นสูงสุดใต้จุดนี้ที่ต่ำกว่า startY (เฉพาะ collider ของบ้าน)
    private static float? FloorAt(Vector3 p, Transform house, float startY)
    {
        var hits = Physics.RaycastAll(new Vector3(p.x, startY, p.z), Vector3.down, startY + 1f, ~0, QueryTriggerInteraction.Ignore);
        float? best = null;
        foreach (var h in hits)
        {
            if (!h.collider.transform.IsChildOf(house)) continue;
            if (best == null || h.point.y > best) best = h.point.y;
        }
        return best;
    }

    private static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
