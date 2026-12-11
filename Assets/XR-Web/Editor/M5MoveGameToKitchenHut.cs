using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ย้ายฉากเกม (GameplayTest_M1) จากบ้านไทยหลังเก่าไปเรือนครัวใหม่ (KitchenHut) ในครั้งเดียว:
// 1) Swap Scene To KitchenHut: ซ่อนตัวบ้าน/ลานเก่า ลดของในครัวลงตามพื้นใหม่ (1.6 → 0.6 ม.) ใส่ FBX เรือนครัวตามตำแหน่งบ้านเดิม
// 2) ลด GameplaySystems (จุดล้าง หั่น เตา วัตถุดิบ) ลงเท่ากัน · ทำครั้งเดียว (จำไว้ใน KitchenHutFit_Marker)
// 3) ปิดทางลาดบันไดบ้านเก่า (ThaiHouse_StairsRamp)
// 4) Fit Kitchen To Thai House: วางจุดทำอาหารบนโมเดลครัวที่ลดลงแล้ว
// 5) Setup Garden Harvest: ผักในสวน ตะกร้า ป้าแสง · 6) ท้องฟ้า/แดด (Setup KitchenHut Sky And Light)
// กดซ้ำได้ · Undo ได้ · ต้องกด Cmd+S บันทึกฉากเอง
public static class M5MoveGameToKitchenHut
{
    private const string Marker = "KitchenHutFit_Marker";

    [System.Serializable] private class OldParts { public float offsetY = -1f; }

    [MenuItem("Tools/Cookverse Thai/M5/Move Game To KitchenHut (all steps)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        Transform Find(string n) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == n);

        Transform house = Find("ThaiHouse"), systems = Find("GameplaySystems");
        if (house == null || systems == null)
        {
            Debug.LogError("[KitchenHut] ไม่พบ ThaiHouse หรือ GameplaySystems · เปิดฉาก GameplayTest_M1 ก่อน");
            return;
        }
        Undo.SetCurrentGroupName("Move Game To KitchenHut");

        // 1) เรือนครัว
        M5KitchenHutSwap.Swap();

        // 2) ลดจุดทำอาหารตามพื้นครัวใหม่ (ครั้งเดียว)
        if (Find(Marker) == null)
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/XR-Web/Art/KitchenHut/KitchenHut_OldParts.json");
            float dy = json != null ? JsonUtility.FromJson<OldParts>(json.text).offsetY : -1f;
            Undo.RecordObject(systems, "Move Game To KitchenHut");
            systems.position += Vector3.up * dy;
            var m = new GameObject(Marker);
            m.transform.localPosition = new Vector3(0f, dy, 0f);
            Undo.RegisterCreatedObjectUndo(m, "Move Game To KitchenHut");
            Debug.Log($"[KitchenHut] ลดจุดทำอาหาร {dy:+0.00;-0.00} ม.");
        }

        // 3) ทางลาดบ้านเก่า
        var ramp = Find("ThaiHouse_StairsRamp");
        if (ramp != null && ramp.gameObject.activeSelf)
        {
            Undo.RecordObject(ramp.gameObject, "Move Game To KitchenHut");
            ramp.gameObject.SetActive(false);
        }

        // 4) จุดทำอาหาร + 5) สวน
        Physics.SyncTransforms();
        M1KitchenFit.Fit();
        Physics.SyncTransforms();
        M5GardenHarvestSetup.Setup();
        M5KitchenHutLook.Setup();      // ท้องฟ้า แดด หมอก (ค่าแสงเป็นของแต่ละฉาก)

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[KitchenHut] ย้ายเกมเข้าเรือนครัวใหม่แล้ว · กด Cmd+S บันทึกฉาก แล้วกด Play ลองเล่น");
    }
}
