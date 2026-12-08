using UnityEngine;

// รางล้างน้ำขัง: เริ่มเกมน้ำเต็ม · ดึงจุกออกจากรู = น้ำค่อย ๆ ลด · เสียบจุกคืน = น้ำหยุดลด
// เติมน้ำได้ด้วยขัน (DipperPour เรียก AddWater) · น้ำต่ำกว่า minLevelToWash = ล้างผักไม่ได้
// ใช้คู่กับ StationZone (action = Wash) ที่มีอยู่แล้ว: สคริปต์นี้แค่เปิด/ปิด collider ของโซนล้างตามระดับน้ำ
// (ห้ามปิดแค่ตัว component เพราะ Unity ยังส่ง OnTrigger ให้ MonoBehaviour ที่ถูกปิดอยู่)
public class WashTroughWater : WaterReceiver
{
    [Header("Water surface (SM_TK_WashTrough_Water)")]
    public Transform waterSurface;
    [Tooltip("ความสูง local Y ของผิวน้ำตอนเต็ม / ตอนหมด (ค่าจาก custom property tk_level_full_z / tk_level_empty_z ใน Blender)")]
    public float fullLocalY = 0.765f;
    public float emptyLocalY = 0.616f;
    [Range(0f, 1f)] public float level = 1f;

    [Header("Plug (SM_TK_WashTrough_Plug)")]
    public Transform plug;
    [Tooltip("ตำแหน่งจุกตอนเสียบอยู่ในรู (สร้าง empty วางไว้ที่รู)")]
    public Transform plugSeat;
    [Tooltip("จุกห่างจากรูเกินเท่านี้ (ม.) = ถือว่าดึงออกแล้ว")]
    public float plugOutDistance = 0.03f;
    [Tooltip("เวลาที่น้ำเต็มรางระบายจนหมด (วินาที)")]
    public float drainSeconds = 6f;

    [Header("Washing")]
    [Tooltip("Collider ของ StationZone (Wash) ที่ครอบน้ำในราง")]
    public Collider washZoneCollider;
    [Range(0f, 1f)] public float minLevelToWash = 0.3f;

    [Header("Optional FX")]
    public AudioSource drainSound;
    public ParticleSystem drainSwirl;

    public bool IsPlugOut =>
        plug != null && plugSeat != null &&
        Vector3.Distance(plug.position, plugSeat.position) > plugOutDistance;

    public bool CanWash => level >= minLevelToWash;

    void Update()
    {
        bool draining = IsPlugOut && level > 0f;
        if (draining) level = Mathf.Max(0f, level - Time.deltaTime / Mathf.Max(0.1f, drainSeconds));

        ApplyLevel();
        SetFx(drainSound, drainSwirl, draining);
    }

    // เรียกจาก DipperPour ตอนเทน้ำลงราง (amount = สัดส่วนของรางเต็ม 0..1)
    public override void AddWater(float amount)
    {
        if (amount <= 0f) return;
        level = Mathf.Min(1f, level + amount);
        ApplyLevel();
    }

    void ApplyLevel()
    {
        if (waterSurface != null)
        {
            Vector3 p = waterSurface.localPosition;
            p.y = Mathf.Lerp(emptyLocalY, fullLocalY, level);
            waterSurface.localPosition = p;
            waterSurface.gameObject.SetActive(level > 0.01f);
        }
        if (washZoneCollider != null) washZoneCollider.enabled = CanWash;
    }

    static void SetFx(AudioSource a, ParticleSystem p, bool on)
    {
        if (a != null && a.isPlaying != on) { if (on) a.Play(); else a.Stop(); }
        if (p != null && p.isPlaying != on) { if (on) p.Play(); else p.Stop(); }
    }

    void OnValidate() => ApplyLevel();
}
