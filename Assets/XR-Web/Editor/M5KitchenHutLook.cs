using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ตั้งแสง/ท้องฟ้า/หมอก ของฉากเรือนครัว ให้ใกล้ภาพที่เรนเดอร์ใน Blender
// เมนู Tools > Cookverse Thai > M5 > Setup KitchenHut Sky And Light (กดซ้ำได้)
// - แดดสาด: อุ่น แรง เฉียง 38° (Directional Light) + เงานุ่ม
// - ท้องฟ้า Skybox/Procedural สีฟ้าอ่อน แสงรอบตัวมาจากท้องฟ้า
// - หมอกจาง ๆ (Linear 60–450 ม.) ให้ป่าและภูเขาไกล ๆ จางเป็นสีฟ้าเทา เหมือนใน Blender
// - กล้องทุกตัวมองไกลถึง 800 ม. (ภูเขาอยู่ไกล 105–285 ม.)
public static class M5KitchenHutLook
{
    private const string SkyPath = "Assets/XR-Web/Art/KitchenHut/SKY_KH_Procedural.mat";
    private static readonly Color Haze = new Color(0.80f, 0.87f, 0.95f);

    [MenuItem("Tools/Cookverse Thai/M5/Setup KitchenHut Sky And Light")]
    public static void Setup()
    {
        // ท้องฟ้า
        var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if (sky == null)
        {
            sky = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(sky, SkyPath);
        }
        sky.SetFloat("_SunDisk", 2f);
        sky.SetFloat("_SunSize", 0.05f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 0.6f);
        sky.SetColor("_SkyTint", new Color(0.30f, 0.52f, 0.92f));
        sky.SetColor("_GroundColor", new Color(0.55f, 0.6f, 0.5f));
        sky.SetFloat("_Exposure", 1.4f);
        EditorUtility.SetDirty(sky);

        // แดด
        Light sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null)
        {
            Undo.RecordObject(sun, "KitchenHut Look"); Undo.RecordObject(sun.transform, "KitchenHut Look");
            sun.color = new Color(1f, 0.90f, 0.74f);
            sun.intensity = 2.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;
            sun.transform.rotation = Quaternion.Euler(38f, -35f, 0f);   // แดดเฉียง เงายาว แสงสาดเข้าชาน
            RenderSettings.sun = sun;
        }

        RenderSettings.skybox = sky;
        // แสงรอบตัวแบบไล่สี 3 ชั้น: ไม่ต้อง Generate Lighting ก่อน
        // (แบบ Skybox ใน Unity 6 ต้อง bake ก่อน ไม่งั้นแสงรอบตัวเป็น 0 เงาดำสนิท)
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.86f, 0.90f, 1.0f);
        RenderSettings.ambientEquatorColor = new Color(0.80f, 0.74f, 0.62f);
        RenderSettings.ambientGroundColor = new Color(0.50f, 0.44f, 0.34f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 0.8f;

        // หมอก
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Haze;
        RenderSettings.fogStartDistance = 90f;
        RenderSettings.fogEndDistance = 600f;

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(cam, "KitchenHut Look");
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 800f);
            cam.clearFlags = CameraClearFlags.Skybox;
        }

        // Scene view: เปิดท้องฟ้า + หมอก (ปุ่มเอฟเฟกต์บนแถบ Scene)
        foreach (SceneView sv in SceneView.sceneViews)
        {
            sv.sceneViewState.showSkybox = true;
            sv.sceneViewState.showFog = true;
            sv.sceneLighting = true;
            sv.Repaint();
        }

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Debug.Log($"[KitchenHut] กล้อง {cam.name}: clear={cam.clearFlags} far={cam.farClipPlane}");
        Debug.Log($"[KitchenHut] skybox={(RenderSettings.skybox ? RenderSettings.skybox.shader.name : "ไม่มี")}");

        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[KitchenHut] ตั้งแดด ท้องฟ้า หมอก แล้ว · กด Cmd+S เพื่อบันทึกฉาก · ดูผลจริงในแท็บ Game (Scene view แบบ Iso จะดูไม่เหมือน)");
    }
}
