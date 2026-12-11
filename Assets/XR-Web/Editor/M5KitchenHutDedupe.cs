using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ของในครัวเดิมซ้อนกัน 2 ชุด (ผิวลายกระพริบเป็นปื้น ๆ):
// SM_KH_Hut.fbx มีของในครัวเดิมติดมาด้วย (ใน Blender เป็นคอลเลกชันที่ลิงก์ไว้ใต้ COL_KH_Hut)
// และเมนู Swap Scene To KitchenHut ก็เก็บ SM_TK_KitchenItems / SM_TK_Props เดิมไว้ที่ตำแหน่งเดียวกัน
// เมนูนี้ปิดชุดที่ติดมากับ SM_KH_Hut ทิ้ง เหลือชุดเดิม (texture ที่ bake ถูกต้อง + สคริปต์หยิบจับที่ใส่ไว้แล้ว)
// เมนู Tools > Cookverse Thai > M5 > Hide Duplicate Kitchen Items In Hut (กดซ้ำได้)
public static class M5KitchenHutDedupe
{
    [MenuItem("Tools/Cookverse Thai/M5/Hide Duplicate Kitchen Items In Hut")]
    public static void Run()
    {
        var oldNames = new HashSet<string>();
        var huts = new List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == "SM_KH_Hut") huts.Add(t);
            if (t.name == "SM_TK_KitchenItems" || t.name == "SM_TK_Props")
                foreach (var c in t.GetComponentsInChildren<Transform>(false))   // เฉพาะที่เปิดอยู่
                    if (c != t) oldNames.Add(c.name);
        }
        if (huts.Count == 0) { Debug.LogWarning("[KitchenHut] ไม่เจอ SM_KH_Hut ในฉาก"); return; }

        int hidden = 0;
        var noTwin = new List<string>();
        foreach (var hut in huts)
        {
            var sample = new List<string>();
            foreach (Transform c in hut) if (sample.Count < 25) sample.Add(c.name);
            Debug.Log($"[KitchenHut] {hut.name}: ลูกชั้นแรก {hut.childCount} ชิ้น เช่น " + string.Join(", ", sample));
            Hide(hut, oldNames, noTwin, ref hidden);
        }
        Debug.Log($"[KitchenHut] ชื่อของเดิมที่เปิดอยู่ {oldNames.Count} ชื่อ");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[KitchenHut] ปิดของซ้ำใน SM_KH_Hut {hidden} ชิ้น · กด Cmd+S");
        if (noTwin.Count > 0)
            Debug.Log("[KitchenHut] ชิ้น SM_TK_ ใน SM_KH_Hut ที่ไม่มีคู่ในชุดเดิม (ยังเปิดไว้): " + string.Join(", ", noTwin));
    }

    // ไล่ทุกชั้น: เจอชื่อที่ชุดเดิมมี → ปิดตัวนั้น (ลูกปิดตาม) ไม่ต้องลงไปต่อ
    private static void Hide(Transform t, HashSet<string> oldNames, List<string> noTwin, ref int hidden)
    {
        foreach (Transform c in t)
        {
            if (oldNames.Contains(c.name))
            {
                if (c.gameObject.activeSelf)
                {
                    Undo.RecordObject(c.gameObject, "Hide duplicate kitchen items");
                    c.gameObject.SetActive(false);
                    hidden++;
                }
                continue;
            }
            if (c.name.StartsWith("SM_TK_") && c.childCount == 0) noTwin.Add(c.name);
            Hide(c, oldNames, noTwin, ref hidden);
        }
    }
}
