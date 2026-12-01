using UnityEngine;

// ขันตักน้ำ (SM_TK_Dipper): จุ่มขันลงในโอ่ง = มีน้ำในขัน · เอียงขันเหนือราง = เทน้ำ → WashTroughWater.AddWater
// ไม่ผูกกับระบบหยิบของ ใช้ได้กับ XR Grab Interactable ที่ใส่ไว้บนขันอยู่แล้ว
public class DipperPour : MonoBehaviour
{
    [Tooltip("จุดกลางก้นขัน (สร้าง empty เป็นลูกของขัน วางไว้ในก้นขัน)")]
    public Transform bowlPoint;
    [Tooltip("Trigger ที่ครอบผิวน้ำในโอ่ง (SM_TK_WaterJar)")]
    public Collider jarWater;
    [Tooltip("Trigger กล่องเหนือราง ขนาดเท่าปากราง สูงขึ้นไป ~30 ซม.")]
    public Collider troughPourArea;
    public WashTroughWater trough;

    [Header("Amounts")]
    [Tooltip("ขันเต็ม 1 ขัน = เติมรางได้กี่ส่วน (0.15 = ประมาณ 7 ขันเต็มราง)")]
    public float scoopAmount = 0.15f;
    [Tooltip("เอียงเกินกี่องศาถึงเริ่มเท")]
    public float pourAngle = 70f;
    public float pourSeconds = 0.8f;

    [Header("Visuals (optional)")]
    [Tooltip("ผิวน้ำในขัน แสดงเมื่อมีน้ำ")]
    public GameObject waterInDipper;
    public ParticleSystem pourStream;

    float water;   // 0..1 ของขันเต็ม

    void Update()
    {
        if (bowlPoint == null) return;
        Vector3 p = bowlPoint.position;

        // ตักน้ำ
        if (jarWater != null && jarWater.bounds.Contains(p)) water = 1f;

        // เท: ขันเอียงเกิน pourAngle
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        bool pouring = water > 0f && tilt > pourAngle;
        if (pouring)
        {
            float d = Mathf.Min(water, Time.deltaTime / Mathf.Max(0.1f, pourSeconds));
            water -= d;
            if (trough != null && troughPourArea != null && troughPourArea.bounds.Contains(p))
                trough.AddWater(d * scoopAmount);
        }

        if (waterInDipper != null) waterInDipper.SetActive(water > 0.05f);
        if (pourStream != null && pourStream.isPlaying != pouring) { if (pouring) pourStream.Play(); else pourStream.Stop(); }
    }
}
