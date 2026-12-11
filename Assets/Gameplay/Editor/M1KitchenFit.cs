using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// ย้ายจุดทำผัดกะเพรา (ล้าง → หั่น → ผัด → จัดจาน → เสิร์ฟ) ไปไว้บนโมเดลครัวใหม่ของบ้านไทย (ThaiHouse.prefab)
// และเลิกใช้โมเดลครัวเก่า (Meshy M5_* และกล่อง blockout)
// - จุดล้าง → รางล้าง SM_TK_WashTrough · จุดหั่น → เขียง SM_TK_ChoppingBoard · เตา/กระทะ → กระทะบนเตาอั้งโล่ SM_TK_Wok
// - ของที่หยิบได้ใช้หน้าตาโมเดลใหม่: มีด ตะหลิว ขวดน้ำมัน ขวดน้ำปลา ถ้วยซอส จาน (ตัวที่วางในบ้านถูกซ่อน กันซ้อนสองชิ้น)
// - ไก่ในตู้เย็น · กระเทียมในตะกร้าผัก · จุดเก็บวัตถุดิบบนเคาน์เตอร์ล้าง · จุดเสิร์ฟบนโต๊ะเตี้ย
// - ตู้เย็นเปิดปิดได้ มีไอเย็น (HouseFridge)
// - เตาอั้งโล่: เปลวไฟของเตาใช้ไฟจริงในโมเดล (ติดตามระดับไฟจากปุ่ม)
// กดซ้ำได้ (วางตามตำแหน่งโมเดลบ้านทุกครั้ง) · Undo ได้
public static class M1KitchenFit
{
    private const string VisualName = "Visual_TK";

    [MenuItem("Tools/Cookverse Thai/M1/Fit Kitchen To Thai House (Wash · Cut · Stove · Fridge)")]
    public static void Fit()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        Transform Find(string n) => all.FirstOrDefault(t => t != null && t.name == n);

        Transform house = Find("ThaiHouse");
        Transform systems = Find("GameplaySystems");
        if (house == null || systems == null) { Debug.LogError("[ครัว] ไม่พบ ThaiHouse หรือ GameplaySystems ในฉาก"); return; }
        var houseParts = new Dictionary<string, Transform>();
        foreach (var t in house.GetComponentsInChildren<Transform>(true))
            if (!houseParts.ContainsKey(t.name)) houseParts[t.name] = t;
        Transform H(string n) => houseParts.TryGetValue(n, out var t) ? t : null;
        Transform G(string n) => systems.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);

        Physics.SyncTransforms();
        Undo.SetCurrentGroupName("Fit Kitchen To Thai House");
        var log = new List<string>();
        Vector3 oldBack = systems.TransformDirection(Vector3.back);

        // ---------- 1) ย้ายทั้งสถานี ----------
        MoveStation(G("WashStation"), oldBack, house, log, "จุดล้าง",
            () => G("BasinPoint").position,
            () => { var b = SelfBounds(H("SM_TK_WashTrough")); return new Vector3(b.center.x, b.min.y + 0.06f, b.center.z); },
            H("SM_TK_WashTrough"), new[] { "WashStationUI" }, all);

        MoveStation(G("CutStation"), oldBack, house, log, "จุดหั่น",
            () => TopCenter(MeshBounds(G("CuttingBoard_Station"))),
            () => TopCenter(SelfBounds(H("SM_TK_ChoppingBoard"))),
            H("SM_TK_ChoppingBoard"), new[] { "CutStationUI" }, all);

        MoveStation(G("StoveStation"), oldBack, house, log, "เตา",
            () => BottomCenter(MeshBounds(G("Pan_Base"))),
            () => BottomCenter(SelfBounds(H("SM_TK_Wok"))),
            H("SM_TK_Wok"), new[] { "StoveStationUI", "SeasoningShelfUI", "SauceBowlUI" }, all);

        // ---------- 2) ของที่หยิบได้ → หน้าตาโมเดลใหม่ ----------
        SwapVisual(G("Kitchen_Knife"), H("SM_TK_Utensil_Cleaver"), keepPlace: true, log);
        SwapVisual(G("Spatula_Grabbable"), H("SM_TK_Spatula"), keepPlace: true, log);
        SwapVisual(G("Seasoning_cooking_oil"), H("SM_TK_Cond_Oil"), keepPlace: false, log);
        SwapVisual(G("Seasoning_fish_sauce"), H("SM_TK_Cond_FishSauce"), keepPlace: false, log);
        SwapVisual(G("Sauce_Bowl"), H("SM_TK_SauceBowl"), keepPlace: false, log);
        Transform plate = G("Serving_Plate");
        Matrix4x4 plateBefore = plate != null ? plate.localToWorldMatrix : Matrix4x4.identity;
        SwapVisual(plate, H("SM_TK_ServePlate_01"), keepPlace: false, log);
        if (plate != null) FollowUI(all, new[] { "PlatingUI" }, plateBefore, plate.localToWorldMatrix);

        // ซอสหอยนางรมกับน้ำตาล (ยังไม่มีโมเดลใหม่) เรียงต่อจากขวดน้ำปลาบนชั้นเดียวกัน
        Transform oil = G("Seasoning_cooking_oil"), fish = G("Seasoning_fish_sauce");
        if (oil != null && fish != null)
        {
            Vector3 step = fish.position - oil.position; step.y = 0f;
            if (step.sqrMagnitude < 1e-4f) step = house.right * 0.1f;
            step = step.normalized * 0.1f;
            int k = 1;
            foreach (string n in new[] { "Seasoning_oyster_sauce", "Seasoning_sugar" })
            {
                Transform t = G(n);
                if (t == null) continue;
                Bounds b = MeshBounds(t);
                Vector3 target = BottomCenter(MeshBounds(fish)) + step * k++;
                Undo.RecordObject(t, "Fit Kitchen");
                t.position += target - BottomCenter(b);
            }
        }

        // ---------- 3) เตาอั้งโล่: ไฟจริง + ปุ่มไฟหน้าเตา ----------
        var stove = Object.FindObjectsByType<GasStove>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        Transform flame = H("SM_TK_AngLo_02_Flame");
        if (stove != null && flame != null)
        {
            var so = new SerializedObject(stove);
            var oldFlame = so.FindProperty("flame").objectReferenceValue as Transform;
            if (oldFlame != null && oldFlame != flame) Hide(oldFlame);
            so.FindProperty("flame").objectReferenceValue = flame;
            so.ApplyModifiedProperties();
            ClearStatic(flame);
            Undo.RecordObject(flame.gameObject, "Fit Kitchen");
            flame.gameObject.SetActive(false);   // เริ่มแบบไฟดับ เปิดด้วยปุ่ม
            log.Add("ไฟเตาอั้งโล่ใช้เปลวไฟของโมเดลใหม่");
        }
        Transform knob = G("HeatKnob"), wok = H("SM_TK_Wok");
        if (knob != null && wok != null)
        {
            Bounds wb = SelfBounds(wok);
            Vector3 front = -WallDirection(wok.position, house, oldBack);
            Undo.RecordObject(knob, "Fit Kitchen");
            knob.position = new Vector3(wb.center.x, wb.min.y - 0.02f, wb.center.z) + front * (wb.extents.magnitude * 0.6f + 0.12f);
        }

        // ---------- 4) ไก่ในตู้เย็น · กระเทียมในตะกร้าผัก ----------
        // ใช้โมเดลไก่/กระเทียมที่ปั้นใหม่ แทนกล่องสี่เหลี่ยมเดิม และวางตรงที่โมเดลอยู่ในบ้าน
        if (UseHouseMesh(Find("Chicken_Collectible"), H("SM_TK_Meat_ChickenBreast_01")))
            log.Add("ไก่ใช้โมเดลใหม่ (อกไก่ในกล่องในตู้เย็น)");
        int garlic = 0;
        for (int i = 1; i <= 3; i++)
            if (UseHouseMesh(Find($"Garlic_Collectible_{i}"), H($"SM_TK_Veg_Garlic_0{i}"))) garlic++;
        if (garlic > 0) log.Add($"กระเทียม {garlic} หัวใช้โมเดลใหม่ (ตะกร้าผักหน้าครัว)");

        // ---------- 5) จุดเก็บวัตถุดิบ (เคาน์เตอร์ล้าง ฝั่งที่ว่าง) · จุดเสิร์ฟ (โต๊ะเตี้ย) ----------
        Transform zone = Find("CollectionZone_Krapow"), counter = H("SM_TK_WashCounter"), trough = H("SM_TK_WashTrough");
        if (zone != null && counter != null && trough != null)
        {
            Bounds cb = SelfBounds(counter), tb = SelfBounds(trough);
            Vector3 along = cb.size.x > cb.size.z ? Vector3.right : Vector3.forward;
            float freeHalf = (Vector3.Dot(cb.size, along) - Vector3.Dot(tb.size, along)) * 0.25f;
            Vector3 end = cb.center + along * (Vector3.Dot(tb.extents, along) + freeHalf);
            Vector3 other = cb.center - along * (Vector3.Dot(tb.extents, along) + freeHalf);
            // ฝั่งที่ไกลจากเขียง (เขียงวางอยู่อีกฝั่ง)
            Transform board = H("SM_TK_ChoppingBoard");
            if (board != null && (board.position - end).sqrMagnitude < (board.position - other).sqrMagnitude) end = other;
            Undo.RecordObject(zone, "Fit Kitchen");
            zone.position = new Vector3(end.x, cb.max.y + zone.lossyScale.y * 0.5f + 0.005f, end.z);
            zone.rotation = Quaternion.LookRotation(along, Vector3.up);
            log.Add("จุดเก็บวัตถุดิบอยู่บนเคาน์เตอร์ล้าง");
        }
        Transform serve = G("ServePoint"), table = H("SM_TK_LowTable");
        if (serve != null && table != null)
        {
            Matrix4x4 before = serve.localToWorldMatrix;
            Bounds tb = SelfBounds(table);
            var box = serve.GetComponent<BoxCollider>();
            float half = box != null ? box.size.y * serve.lossyScale.y * 0.5f : 0.05f;
            Undo.RecordObject(serve, "Fit Kitchen");
            serve.position = new Vector3(tb.center.x, tb.max.y + half, tb.center.z);
            FollowUI(all, new[] { "ServeUI" }, before, serve.localToWorldMatrix);
            log.Add("จุดเสิร์ฟอยู่บนโต๊ะเตี้ย");
        }

        // ---------- 6) ตู้เย็น ----------
        SetupFridge(scene, house, H, log);

        // ---------- 7) ลบโมเดลครัวเก่า ----------
        RemoveOldKitchen(systems, log);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ครัว] " + string.Join(" · ", log));
    }

    // ---------- สถานี ----------
    private static void MoveStation(Transform station, Vector3 oldBack, Transform house, List<string> log, string label,
                                    System.Func<Vector3> anchor, System.Func<Vector3> target, Transform houseObj,
                                    string[] uis, Transform[] all)
    {
        if (station == null || houseObj == null) { log.Add($"{label}: ไม่พบ"); return; }
        Matrix4x4 before = station.localToWorldMatrix;
        Undo.RecordObject(station, "Fit Kitchen");

        // หมุนให้ "หลังสถานี" (ฝั่งชิดผนังของครัวเก่า) หันเข้าผนังที่ใกล้โมเดลใหม่ที่สุด
        Vector3 newBack = WallDirection(target(), house, oldBack);
        Vector3 curBack = station.rotation * Quaternion.Inverse(StationBaseRotation(station)) * oldBack;
        float yaw = Mathf.Round(Vector3.SignedAngle(Flat(curBack), Flat(newBack), Vector3.up) / 90f) * 90f;
        if (Mathf.Abs(yaw) > 0.1f) station.RotateAround(anchor(), Vector3.up, yaw);

        station.position += target() - anchor();
        FollowUI(all, uis, before, station.localToWorldMatrix);
        log.Add($"{label} → {houseObj.name}");
    }

    // การหมุนตั้งต้นของสถานี = การหมุนของแม่ (ตอนยังไม่เคยหมุน) · ใช้คำนวณว่าตอนนี้หมุนไปแล้วเท่าไร
    private static Quaternion StationBaseRotation(Transform station) =>
        station.parent != null ? station.parent.rotation : Quaternion.identity;

    // UI ของสถานีขยับตามสถานี (ตำแหน่ง/การหมุนเดียวกัน)
    private static void FollowUI(Transform[] all, string[] names, Matrix4x4 before, Matrix4x4 after)
    {
        if (names == null) return;
        Matrix4x4 delta = after * before.inverse;
        Quaternion rot = delta.rotation;
        foreach (string n in names)
        {
            Transform ui = all.FirstOrDefault(t => t != null && t.name == n);
            if (ui == null) continue;
            Undo.RecordObject(ui, "Fit Kitchen");
            ui.SetPositionAndRotation(delta.MultiplyPoint3x4(ui.position), rot * ui.rotation);
        }
    }

    // ทิศไปหาผนังที่ใกล้ที่สุด (ยิงแนวนอน 4 ทิศตามแกนบ้าน ชนเฉพาะ collider ของบ้าน)
    private static Vector3 WallDirection(Vector3 p, Transform house, Vector3 fallback)
    {
        Vector3[] dirs = { house.right, -house.right, house.forward, -house.forward };
        float best = float.MaxValue;
        Vector3 bestDir = fallback;
        foreach (Vector3 d in dirs)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.35f, Flat(d), 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!h.collider.transform.IsChildOf(house)) continue;
                if (h.distance < best) { best = h.distance; bestDir = Flat(d); }
            }
        }
        return bestDir;
    }

    // ---------- ของที่หยิบได้ ----------
    // keepPlace = true: ของอยู่ที่เดิม (มีดบนเขียง ตะหลิวข้างกระทะ) หมุนโมเดลใหม่ให้แกนยาว/แกนบางตรงกับของเดิม
    // keepPlace = false: ย้ายของไปวางตรงที่โมเดลใหม่วางอยู่ในบ้าน (ขวด ถ้วย จาน)
    private static void SwapVisual(Transform grab, Transform houseObj, bool keepPlace, List<string> log)
    {
        if (grab == null || houseObj == null) { log?.Add($"ข้าม {(grab != null ? grab.name : houseObj?.name)}"); return; }

        var oldVisual = grab.Find(VisualName);
        if (oldVisual != null) Undo.DestroyObjectImmediate(oldVisual.gameObject);
        var oldRenderers = grab.GetComponentsInChildren<MeshRenderer>(true);
        Bounds ob = MeshBounds(grab);
        MeshFilter oldMain = grab.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                                  .OrderByDescending(f => Vector3.Scale(f.sharedMesh.bounds.size, f.transform.lossyScale).sqrMagnitude).FirstOrDefault();
        Bounds hb = MeshBounds(houseObj);

        Undo.RecordObject(grab, "Fit Kitchen");
        if (!keepPlace)
        {
            grab.position += BottomCenter(hb) - BottomCenter(ob) + Vector3.up * 0.002f;
        }

        var container = new GameObject(VisualName).transform;
        Undo.RegisterCreatedObjectUndo(container.gameObject, "Fit Kitchen");
        container.SetParent(grab, false);
        foreach (var mr in houseObj.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var piece = new GameObject("TK_" + mr.name);
            piece.transform.SetParent(container, false);
            piece.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
            Vector3 ls = mr.transform.lossyScale, cs = container.lossyScale;
            piece.transform.localScale = new Vector3(ls.x / cs.x, ls.y / cs.y, ls.z / cs.z);
            piece.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
        }

        if (keepPlace)
        {
            // แกนยาวและแกนบางของโมเดลใหม่ → ตรงกับของเดิม แล้ววางกลางตรงกลางของเดิม
            MeshFilter newMain = houseObj.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                                         .OrderByDescending(f => f.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (oldMain != null && newMain != null)
            {
                Quaternion from = AxisFrame(newMain), to = AxisFrame(oldMain);
                Quaternion r = to * Quaternion.Inverse(from);
                Vector3 pivot = MeshBounds(container).center;
                foreach (Transform piece in container)
                {
                    piece.position = pivot + r * (piece.position - pivot);
                    piece.rotation = r * piece.rotation;
                }
            }
            Vector3 shift = ob.center - MeshBounds(container).center;
            foreach (Transform piece in container) piece.position += shift;
        }

        foreach (var r in oldRenderers)
        {
            if (r == null || r.transform.IsChildOf(container)) continue;
            Undo.RecordObject(r, "Fit Kitchen");
            r.enabled = false;
        }
        Hide(houseObj);
        log?.Add($"{grab.name} ใช้โมเดล {houseObj.name}");
    }

    // กรอบแกน (ยาว, บาง) ของ mesh ในพื้นที่โลก
    private static Quaternion AxisFrame(MeshFilter f)
    {
        Vector3 s = Vector3.Scale(f.sharedMesh.bounds.size, Abs(f.transform.lossyScale));
        Vector3[] axes = { f.transform.right, f.transform.up, f.transform.forward };
        float[] len = { s.x, s.y, s.z };
        int longI = System.Array.IndexOf(len, len.Max());
        int thinI = System.Array.IndexOf(len, len.Min());
        if (thinI == longI) thinI = (longI + 1) % 3;
        return Quaternion.LookRotation(axes[longI], axes[thinI]);
    }

    // วัตถุดิบที่ตัวมันเองเป็นกล่อง (MeshFilter บนตัว): เปลี่ยน mesh/วัสดุเป็นโมเดลบ้าน ย้ายไปตรงโมเดลบ้าน ปรับ BoxCollider ตาม mesh
    // ระบบหั่น (IngredientIdentity.CreateCutPieces) ใช้ mesh เดียวกันนี้แบ่งเป็นชิ้น
    private static bool UseHouseMesh(Transform item, Transform houseObj)
    {
        if (item == null || houseObj == null) return false;
        var mf = item.GetComponent<MeshFilter>();
        var mr = item.GetComponent<MeshRenderer>();
        var hf = houseObj.GetComponent<MeshFilter>();
        var hr = houseObj.GetComponent<MeshRenderer>();
        if (mf == null || mr == null || hf == null || hr == null || hf.sharedMesh == null) return false;

        Undo.RecordObject(mf, "Fit Kitchen");
        Undo.RecordObject(mr, "Fit Kitchen");
        Undo.RecordObject(item, "Fit Kitchen");
        mf.sharedMesh = hf.sharedMesh;
        mr.sharedMaterials = hr.sharedMaterials;
        mr.enabled = true;
        item.SetPositionAndRotation(houseObj.position, houseObj.rotation);
        Vector3 ps = item.parent != null ? item.parent.lossyScale : Vector3.one, hs = houseObj.lossyScale;
        item.localScale = new Vector3(hs.x / ps.x, hs.y / ps.y, hs.z / ps.z);

        var box = item.GetComponent<BoxCollider>();
        if (box != null)
        {
            Undo.RecordObject(box, "Fit Kitchen");
            Bounds b = hf.sharedMesh.bounds;
            box.center = b.center;
            // ชิ้นบางมาก (อกไก่ 3 ซม.) ให้หนาขึ้นนิด จับง่าย
            Vector3 world = Vector3.Scale(b.size, Abs(item.lossyScale));
            Vector3 minWorld = Vector3.Max(world, Vector3.one * 0.04f);
            box.size = new Vector3(b.size.x * minWorld.x / Mathf.Max(world.x, 1e-5f),
                                   b.size.y * minWorld.y / Mathf.Max(world.y, 1e-5f),
                                   b.size.z * minWorld.z / Mathf.Max(world.z, 1e-5f));
        }

        // เอาโมเดลเก่าที่วางทับไว้ (Meshy) ออก
        foreach (var m in item.GetComponentsInChildren<M5KitchenDressed>(true)) Undo.DestroyObjectImmediate(m.gameObject);
        Hide(houseObj);
        return true;
    }

    private static void Place(Transform item, Transform houseObj, float lift, List<string> log, string msg)
    {
        if (item == null || houseObj == null) return;
        Bounds hb = MeshBounds(houseObj), ib = MeshBounds(item);
        Undo.RecordObject(item, "Fit Kitchen");
        item.position += new Vector3(hb.center.x, hb.max.y + lift, hb.center.z) - BottomCenter(ib);
        if (msg != null) log?.Add(msg);
    }

    // ---------- ตู้เย็น ----------
    private static void SetupFridge(Scene scene, Transform house, System.Func<string, Transform> H, List<string> log)
    {
        Transform door = H("SM_TK_Fridge_Door"), body = H("SM_TK_Fridge_Body");
        if (door == null || body == null) { log.Add("ไม่พบตู้เย็นในบ้าน"); return; }

        ClearStatic(door);
        var col = door.GetComponent<BoxCollider>();
        if (col == null) col = Undo.AddComponent<BoxCollider>(door.gameObject);   // ขนาดพอดีบานอัตโนมัติ
        var interactable = door.GetComponent<XRSimpleInteractable>();
        if (interactable == null) interactable = Undo.AddComponent<XRSimpleInteractable>(door.gameObject);

        var old = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<HouseFridge>(true)).FirstOrDefault();
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var root = new GameObject("ThaiHouse_Fridge");
        Undo.RegisterCreatedObjectUndo(root, "Fit Kitchen");
        root.transform.position = body.position;
        var fridge = root.AddComponent<HouseFridge>();

        // ไอเย็น: ออกจากช่องตู้ด้านหน้า ไหลออกมาแล้วตกลงพื้นช้า ๆ
        Transform mistPoint = H("EMPTY_FridgeMist_Main");
        Bounds bb = MeshBounds(body), db = MeshBounds(door);
        Vector3 front = Flat(db.center - bb.center);
        if (front.sqrMagnitude < 1e-4f) front = -house.forward;
        Vector3 mistPos = mistPoint != null ? mistPoint.position : bb.center;
        var mistGo = new GameObject("FridgeMist");
        mistGo.transform.SetParent(root.transform, false);
        mistGo.transform.SetPositionAndRotation(mistPos, Quaternion.LookRotation(front, Vector3.up));
        var ps = mistGo.AddComponent<ParticleSystem>();
        ConfigureMist(ps, front, bb);

        var so = new SerializedObject(fridge);
        so.FindProperty("door").objectReferenceValue = door;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("doorInteractable").objectReferenceValue = interactable;
        so.FindProperty("mist").objectReferenceValue = ps;
        so.ApplyModifiedPropertiesWithoutUndo();
        log.Add("ตู้เย็นเปิดปิดได้ มีไอเย็น");
    }

    private static void ConfigureMist(ParticleSystem ps, Vector3 front, Bounds body)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.92f, 0.97f, 1f, 0.22f);
        main.gravityModifier = 0.02f;          // อากาศเย็นหนัก ไหลลงช้า ๆ
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        var emission = ps.emission;
        emission.rateOverTime = 28f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(body.size.x * 0.7f, body.size.y * 0.6f, 0.05f);   // แผ่นบางที่ปากตู้ (แกน z = ทิศหน้าตู้)
        shape.randomDirectionAmount = 0.25f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(front.x * 0.06f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.06f);
        vel.z = new ParticleSystem.MinMaxCurve(front.z * 0.06f);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        color.color = g;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        if (mat != null) renderer.sharedMaterial = mat;
    }

    // ---------- ลบโมเดลครัวเก่า ----------
    private static void RemoveOldKitchen(Transform systems, List<string> log)
    {
        int removed = 0;
        foreach (var m in systems.GetComponentsInChildren<M5KitchenDressed>(true))
        {
            Transform parent = m.transform.parent;
            bool hasNew = parent != null && parent.Find(VisualName) != null;
            // ของที่ยังไม่มีโมเดลใหม่ (ซอสหอยนางรม น้ำตาล ฯลฯ): เปิดกล่องเดิมกลับมาให้ยังเห็น
            if (!hasNew && IsGrabbable(parent))
                foreach (var r in m.hiddenRenderers)
                    if (r != null) { Undo.RecordObject(r, "Fit Kitchen"); r.enabled = true; }
            Undo.DestroyObjectImmediate(m.gameObject);
            removed++;
        }

        // กล่อง blockout ของสถานีที่โมเดลบ้านแทนแล้ว
        foreach (string n in new[] { "CuttingBoard_Station", "Pan_Base", "Pan_Handle", "Burner_Flame", "Wok_OnStove" })
        {
            Transform t = systems.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
            if (t == null) continue;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Fit Kitchen");
                r.enabled = false;
            }
        }
        log.Add($"ลบโมเดลครัวเก่า {removed} ชิ้น");
    }

    private static bool IsGrabbable(Transform t) =>
        t != null && (t.GetComponentInParent<XRGrabInteractable>(true) != null);

    // ---------- ตัวช่วย ----------
    private static void Hide(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            Undo.RecordObject(r, "Fit Kitchen");
            r.enabled = false;
        }
    }

    private static void ClearStatic(Transform t)
    {
        foreach (var x in t.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(x.gameObject, 0);
    }

    // ขอบเขตจาก mesh (ใช้ได้แม้ Renderer ถูกปิด/วัตถุถูกซ่อน)
    private static Bounds MeshBounds(Transform t)
    {
        if (t == null) return new Bounds();
        bool any = false;
        var b = new Bounds(t.position, Vector3.zero);
        foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            Bounds wb = TransformBounds(f.transform.localToWorldMatrix, f.sharedMesh.bounds);
            if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
        }
        return b;
    }

    private static Bounds SelfBounds(Transform t)
    {
        var f = t != null ? t.GetComponent<MeshFilter>() : null;
        return f != null && f.sharedMesh != null ? TransformBounds(f.transform.localToWorldMatrix, f.sharedMesh.bounds) : MeshBounds(t);
    }

    private static Bounds TransformBounds(Matrix4x4 m, Bounds local)
    {
        Vector3 c = m.MultiplyPoint3x4(local.center), e = local.extents;
        Vector3 ax = m.MultiplyVector(new Vector3(e.x, 0, 0)), ay = m.MultiplyVector(new Vector3(0, e.y, 0)), az = m.MultiplyVector(new Vector3(0, 0, e.z));
        Vector3 ext = Abs(ax) + Abs(ay) + Abs(az);
        return new Bounds(c, ext * 2f);
    }

    private static Vector3 TopCenter(Bounds b) => new Vector3(b.center.x, b.max.y, b.center.z);
    private static Vector3 BottomCenter(Bounds b) => new Vector3(b.center.x, b.min.y, b.center.z);
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward; }
    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
