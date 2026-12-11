using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// เปลี่ยนหมู่เรือนไทยเดิมในฉากที่เปิดอยู่ เป็นเรือนครัวใหม่ (KitchenHut)
// เมนู Tools > Cookverse Thai > M5 > Swap Scene To KitchenHut
// - ปิด (ไม่ลบ) SM_TK_Ground / SM_TK_Structure / SM_TK_Yard และไฟห้องนอน/โถง
// - ใส่ FBX ใหม่ 5 ไฟล์ที่ (0,0,0)
// - ของในครัวเดิม SM_TK_KitchenItems + ของตกแต่งบางชิ้นใน SM_TK_Props ใช้ต่อ แต่ลดลง 1 ม. (พื้นครัวใหม่ 0.6 ม. จากเดิม 1.6 ม.)
//   ของใน SM_TK_Props ที่เรือนใหม่ไม่ได้ใช้จะถูกปิดไว้ (รายชื่ออยู่ใน KitchenHut_OldParts.json)
// - ย้าย XR Origin ไปยืนบนระเบียงหน้าประตู
// กดซ้ำได้ ไม่ใส่ซ้ำ
public static class M5KitchenHutSwap
{
    private const string Root = "Assets/XR-Web/Art/KitchenHut/";
    private static readonly string[] NewParts = { "SM_KH_Hut", "SM_KH_Colliders", "SM_KH_Yard", "SM_KH_Land", "SM_KH_Animals" };
    private static readonly string[] OldHidden = { "SM_TK_Ground", "SM_TK_Structure", "SM_TK_Yard", "Light_Bedroom", "Light_Hall" };

    [System.Serializable] private class OldParts { public string[] linkedProps; public float offsetY = -1f; }

    [MenuItem("Tools/Cookverse Thai/M5/Swap Scene To KitchenHut")]
    public static void Swap()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        GameObject Find(string n) => all.FirstOrDefault(t => t.name == n)?.gameObject;

        M5KitchenHutMaterials.Build();

        // ฉากเกม (GameplayTest_M1) วางบ้าน ThaiHouse ไว้ที่ (8.9, 0, -0.5) หมุน 180° · ฉากทดสอบวางที่ (0,0,0)
        // ของใหม่ทุกชิ้นวางตามบ้านเดิม จะได้ซ้อนตรงกัน
        var houseGo = Find("ThaiHouse");
        Vector3 basePos = houseGo != null ? houseGo.transform.position : Vector3.zero;
        Quaternion baseRot = houseGo != null ? houseGo.transform.rotation : Quaternion.identity;

        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "KitchenHut_OldParts.json");
        var old = json != null ? JsonUtility.FromJson<OldParts>(json.text) : new OldParts { linkedProps = new string[0] };
        var keep = new HashSet<string>(old.linkedProps ?? new string[0]);
        Vector3 lowered = basePos + Vector3.up * old.offsetY;

        foreach (var n in OldHidden)
        {
            var g = Find(n);
            if (g != null) { Undo.RecordObject(g, "Swap KitchenHut"); g.SetActive(false); }
        }

        // ของในครัวเดิม: ลดลงตามพื้นใหม่
        var items = Find("SM_TK_KitchenItems");
        if (items != null) { Undo.RecordObject(items.transform, "Swap KitchenHut"); items.transform.SetPositionAndRotation(lowered, baseRot); }
        var props = Find("SM_TK_Props");
        if (props != null)
        {
            Undo.RecordObject(props.transform, "Swap KitchenHut");
            props.transform.SetPositionAndRotation(lowered, baseRot);
            foreach (Transform c in props.transform)
            {
                bool used = c.GetComponentsInChildren<Transform>(true).Any(t => keep.Contains(t.name));
                Undo.RecordObject(c.gameObject, "Swap KitchenHut");
                c.gameObject.SetActive(used);
            }
        }
        var kitchenLight = Find("Light_Kitchen");
        if (kitchenLight != null && kitchenLight.transform.position.y > 2.5f)
        {
            Undo.RecordObject(kitchenLight.transform, "Swap KitchenHut");
            kitchenLight.transform.position += new Vector3(0, old.offsetY, 0);
        }

        // FBX ใหม่
        foreach (var n in NewParts)
        {
            if (scene.GetRootGameObjects().Any(g => g.name == n)) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + n + ".fbx");
            if (asset == null) { Debug.LogWarning("[KitchenHut] ไม่พบ " + Root + n + ".fbx"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            go.transform.SetPositionAndRotation(basePos, baseRot);
            Undo.RegisterCreatedObjectUndo(go, "Swap KitchenHut");
            if (n == "SM_KH_Hut" || n == "SM_KH_Colliders") GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            if (n == "SM_KH_Animals")
            {
                // ปลาว่าย + เป็ดเดิน: คลิปเดียววนซ้ำ ผ่าน Animator Controller
                var clip = AssetDatabase.LoadAllAssetsAtPath(Root + n + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                if (clip != null)
                {
                    var ctrlPath = Root + "AC_KH_Animals.controller";
                    var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath);
                    if (ctrl == null) ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, clip);
                    var animator = go.GetComponent<Animator>();
                    if (animator == null) animator = go.AddComponent<Animator>();
                    animator.runtimeAnimatorController = ctrl;
                }
            }
        }

        // ผู้เล่นยืนบนระเบียงหน้าประตู
        all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        var door = Find("SM_KH_Door_L")?.GetComponent<Renderer>();
        var low = Find("SM_KH_ChanLow")?.GetComponent<Renderer>();
        var rig = Find("XR Origin (XR Rig)");
        if (door != null && low != null && rig != null)
        {
            Vector3 d = door.bounds.center, l = low.bounds.center;
            Vector3 p = Vector3.Lerp(d, new Vector3(l.x, d.y, l.z), 0.55f);
            Vector3 face = d - p; face.y = 0;
            Undo.RecordObject(rig.transform, "Swap KitchenHut");
            rig.transform.SetPositionAndRotation(new Vector3(p.x, 0.6f, p.z), Quaternion.LookRotation(face.normalized, Vector3.up));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[KitchenHut] เปลี่ยนเป็นเรือนครัวใหม่แล้ว · ของเดิมปิดไว้ ไม่ได้ลบ · กด Ctrl/Cmd+S เพื่อบันทึกฉาก");
    }
}
