using UnityEditor;
using UnityEngine;

// ตั้งค่าการ import ให้โมเดลบ้านไทยที่ export จาก HouseThai_UnityExport.blend
// (โฟลเดอร์ Assets/XR-Web/Art/ThaiHouse) โดยอัตโนมัติ
// - FBX: ไม่เอากล้อง/ไฟ, สร้าง Lightmap UV ให้ของที่ไม่ขยับ (ตัวบ้าน, Props, พื้น), แปลงวัสดุจาก Blender เป็น URP Lit
// - Texture ที่ลงท้าย _N หรือมี _nor_gl (PolyHaven) = Normal map
// - สีวัสดุจริงมาจาก M5ThaiHouseMaterials.cs (อ่าน ThaiHouse_Materials.json)
// - ใบไม้ที่มีพื้นโปร่ง (ใบมะพร้าว, atlas ใบกล้วย): เปิด Alpha Clip + เรนเดอร์ 2 ด้าน
// ถ้า import ไปแล้วก่อนมีสคริปต์นี้: คลิกขวาโฟลเดอร์ ThaiHouse > Reimport
public class M5ThaiHouseImport : AssetPostprocessor
{
    private const string Root = "Assets/XR-Web/Art/ThaiHouse/";

    private static bool InRoot(string path) => path.Replace('\\', '/').StartsWith(Root);

    private static bool IsAlphaLeaf(string texName) =>
        texName.Contains("PalmFrond") || texName.Contains("BananaAtlas");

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
        // FBX จาก Blender export โดยไม่ bake แกน (bake ใน Blender ทำให้ลูกของวัตถุที่หมุนอยู่ เช่น ชั้นประตูตู้เย็น หลุดตำแหน่ง)
        // ให้ Unity แปลงแกนเองแทน วัตถุจะได้ rotation สะอาด
        mi.bakeAxisConversion = true;

        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool isStatic = file == "SM_TK_Structure" || file == "SM_TK_Props" || file == "SM_TK_Ground";
        mi.generateSecondaryUV = isStatic;
        // พื้นกับตัวบ้านต้องมี Collider ไม่งั้นผู้เล่นตกทะลุพื้น
        mi.addCollider = file == "SM_TK_Ground" || file == "SM_TK_Structure";

        // ไก่ในลานเป็น skinned mesh: rig แบบ Generic ไม่ต้องมีคลิป (ไก่ที่เดินได้ใช้ FBX แยกใน Chicken/)
        if (file == "SM_TK_Yard")
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = false;
        }
        else
        {
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
        }
    }

    void OnPreprocessTexture()
    {
        if (!InRoot(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (name.EndsWith("_N") || name.Contains("_nor_gl"))
        {
            ti.textureType = TextureImporterType.NormalMap;
        }
        else if (IsAlphaLeaf(name))
        {
            ti.alphaIsTransparency = true;
        }
    }

    void OnPostprocessMaterial(Material material)
    {
        if (!InRoot(assetPath)) return;
        if (!material.HasProperty("_BaseMap")) return;
        Texture tex = material.GetTexture("_BaseMap");
        if (tex == null || !IsAlphaLeaf(tex.name)) return;

        material.SetFloat("_Surface", 0f);   // Opaque + Alpha Clip (ถูกกว่า Transparent ใน VR)
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.SetFloat("_Cull", 0f);      // Both
        material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        material.SetOverrideTag("RenderType", "TransparentCutout");
    }
}
