using UnityEngine;

// กะละมังเคลือบ (SM_TK_EnamelBasin): ถือได้ (XR Grab บนตัวกะละมัง) · เริ่มเกมน้ำว่าง
// เติมน้ำ: (1) จุ่มกะละมังลงในน้ำของรางล้าง  (2) เทน้ำด้วยขัน (DipperPour → AddWater)
// เอียงกะละมัง = น้ำหก (ยิ่งเต็มยิ่งหกง่าย) · ถ้าเอียงเหนือภาชนะอื่น (เช่นรางล้าง) น้ำจะเทลงภาชนะนั้น
// มีน้ำพอ = เปิด collider ของโซนล้าง (StationZone action = Wash) ให้ล้างผักในกะละมังได้
public class BasinWater : WaterReceiver
{
    [Header("Water surface (SM_TK_EnamelBasin_Water, ลูกของกะละมัง)")]
    public Transform waterSurface;
    [Tooltip("ค่าจาก custom property ใน Blender: tk_level_full_z / tk_level_empty_z (หน่วยเมตร ตามแกนขึ้นของกะละมัง)")]
    public float fullHeight = 0.08f;
    public float emptyHeight = 0.012f;
    [Tooltip("tk_radius_full / tk_radius_empty · ใช้ย่อผิวน้ำตามทรงกะละมังที่สอบลง")]
    public float fullRadius = 0.176f;
    public float emptyRadius = 0.135f;
    [Range(0f, 1f)] public float level = 0f;

    [Header("Fill by dipping into the trough")]
    [Tooltip("จุดกลางก้นกะละมัง (empty ลูกของกะละมัง)")]
    public Transform bottomPoint;
    [Tooltip("Trigger ที่ครอบน้ำในรางล้าง")]
    public Collider troughWater;
    public WashTroughWater trough;
    [Tooltip("จุ่มค้างกี่วินาทีถึงเต็ม")]
    public float dipFillSeconds = 1.5f;

    [Header("Spill / pour")]
    [Tooltip("มุมเอียงที่เริ่มหก ตอนน้ำน้อย / ตอนน้ำเต็ม")]
    public float spillAngleLow = 70f;
    public float spillAngleFull = 25f;
    public float spillSeconds = 1.2f;
    [Tooltip("ขอบกะละมังด้านที่น้ำไหลออก (empty ที่ขอบปาก) · ไม่ใส่ = ใช้ตำแหน่งกะละมัง")]
    public Transform lip;
    public DipperPour.PourTarget[] pourTargets;

    [Header("Washing")]
    public Collider washZoneCollider;
    [Range(0f, 1f)] public float minLevelToWash = 0.3f;

    [Header("Optional FX")]
    public ParticleSystem spillStream;

    public bool CanWash => level >= minLevelToWash;

    public override void AddWater(float amount)
    {
        if (amount <= 0f) return;
        level = Mathf.Min(1f, level + amount);
        Apply();
    }

    void Update()
    {
        // จุ่มลงราง (รางต้องมีน้ำพอ)
        if (bottomPoint != null && troughWater != null && troughWater.bounds.Contains(bottomPoint.position)
            && (trough == null || trough.CanWash))
            level = Mathf.Min(1f, level + Time.deltaTime / Mathf.Max(0.1f, dipFillSeconds));

        // หก / เท
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        float spillAt = Mathf.Lerp(spillAngleLow, spillAngleFull, level);
        bool spilling = level > 0f && tilt > spillAt;
        if (spilling)
        {
            float d = Mathf.Min(level, Time.deltaTime / Mathf.Max(0.1f, spillSeconds));
            level -= d;
            Vector3 p = lip != null ? lip.position : transform.position;
            if (pourTargets != null)
                foreach (var t in pourTargets)
                    if (t != null && t.area != null && t.receiver != null && t.receiver != this && t.area.bounds.Contains(p))
                    { t.receiver.AddWater(d * t.amountPerScoop); break; }
        }
        if (spillStream != null && spillStream.isPlaying != spilling) { if (spilling) spillStream.Play(); else spillStream.Stop(); }

        Apply();
    }

    void Apply()
    {
        if (waterSurface != null)
        {
            bool show = level > 0.01f;
            waterSurface.gameObject.SetActive(show);
            if (show)
            {
                float h = Mathf.Lerp(emptyHeight, fullHeight, level);
                waterSurface.position = transform.position + transform.up * h;
                // ผิวน้ำอยู่แนวนอนเสมอ แม้กะละมังจะเอียง
                waterSurface.rotation = Quaternion.FromToRotation(transform.up, Vector3.up) * transform.rotation;
                float s = Mathf.Lerp(emptyRadius, fullRadius, level) / Mathf.Max(0.001f, fullRadius);
                waterSurface.localScale = new Vector3(s, waterSurface.localScale.y, s);
            }
        }
        if (washZoneCollider != null) washZoneCollider.enabled = CanWash;
    }

    void OnValidate() => Apply();
}
