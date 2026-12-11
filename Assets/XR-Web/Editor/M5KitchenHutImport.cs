using UnityEditor;
using UnityEngine;

// ตั้งค่าการ import ให้เรือนครัว (ฉาก Blender `KitchenHut` ใน HouseThai.blend) ที่ export มาไว้ใน Assets/XR-Web/Art/KitchenHut
// - SM_KH_Hut: ตัวเรือน ชาน ของในครัว · Lightmap UV + MeshCollider (ผู้เล่นเดิน/วางของได้)
// - SM_KH_Colliders: ทางลาดล่องหน (ชานล่าง → ระเบียง) · ใส่ MeshCollider แล้วลบ MeshRenderer ทิ้ง
// - SM_KH_Yard: ลานบ้าน แปลงผัก ไก่ รั้ว · SM_KH_Land: ทุ่งนา ป่า ภูเขา บ่อปลา (วิวรอบบ้าน ไม่ต้องมี collider)
// - SM_KH_Animals: ปลา 8 ตัว + เป็ด 2 ตัว · คลิปเดียว 360 เฟรม (15 วิ) วนซ้ำ
// สีวัสดุจริงมาจาก M5KitchenHutMaterials.cs (อ่าน KitchenHut_Materials.json)
public class M5KitchenHutImport : AssetPostprocessor
{
    private const string Root = "Assets/XR-Web/Art/KitchenHut/";

    // เปลี่ยนเลขเมื่อแก้กฎ import: Unity จะ import FBX ในโฟลเดอร์ใหม่เอง (2 = ใส่ collider พื้นลาน/รั้ว)
    public override uint GetVersion() => 2;

    private static bool InRoot(string path) => path.Replace('\\', '/').StartsWith(Root);

    void OnPreprocessModel()
    {
        if (!InRoot(assetPath)) return;
        var mi = (ModelImporter)assetImporter;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.bakeAxisConversion = true;

        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        mi.generateSecondaryUV = file == "SM_KH_Hut";
        mi.addCollider = file == "SM_KH_Hut" || file == "SM_KH_Colliders";

        if (file == "SM_KH_Animals")
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
        }
        else if (file == "SM_KH_Yard")
        {
            mi.animationType = ModelImporterAnimationType.Generic;   // ไก่เป็น skinned mesh (นิ่ง)
            mi.importAnimation = false;
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (!InRoot(assetPath)) return;
        if (System.IO.Path.GetFileNameWithoutExtension(assetPath) != "SM_KH_Animals") return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;
        foreach (var c in clips) { c.name = "Swim_Waddle_Loop"; c.loopTime = true; }
        mi.clipAnimations = clips;
    }

    void OnPreprocessTexture()
    {
        if (!InRoot(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (name.EndsWith("_N") || name.Contains("_nor_gl")) ti.textureType = TextureImporterType.NormalMap;
        else if (name.Contains("_A_BC") || name.Contains("BananaAtlas") || name.Contains("RiceBlades")
                 || name.Contains("GardenAtlas") || name.Contains("Ing_Atlas") || name.Contains("VineLeaf")) ti.alphaIsTransparency = true;
    }

    // พื้นให้ผู้เล่นยืน/ผักตกลงได้: ลาน ลานบ้านรอบเรือน กระบะผัก แปลงดิน รั้ว (กันเดินออกนอกสวน)
    // ไม่ใส่ทั้งไฟล์: ต้นไม้ ใบไม้ ทุ่งนา มีเป็นแสนสามเหลี่ยม ใส่ collider แล้วหนัก
    private static readonly string[] WalkPrefixes =
    {
        "SM_TK_Ground", "SM_KH_YardGround", "SM_TK_Garden_RaisedBed", "SM_KH_SoilBeds", "SM_TK_Fence", "SM_TK_YardGate", "SM_KH_PondBank", "SM_KH_PondMud", "SM_KH_PondPier",
    };

    // ทางลาด: เหลือแค่ collider ไม่ต้องเห็น
    void OnPostprocessModel(GameObject root)
    {
        if (!InRoot(assetPath)) return;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (file == "SM_KH_Yard" || file == "SM_KH_Land")
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.gameObject.name;
                if (!System.Array.Exists(WalkPrefixes, p => n.StartsWith(p)) || n.EndsWith("_Alpha")) continue;
                if (mf.GetComponent<MeshCollider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            return;
        }
        if (file != "SM_KH_Colliders") return;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r);
    }
}
