using UnityEngine;

// ขันตักน้ำ (SM_TK_Dipper): จุ่มขันลงในโอ่ง = มีน้ำในขัน · เอียงขันเหนือภาชนะ = เทน้ำ → WaterReceiver.AddWater
// เทได้ทั้งรางล้าง (WashTroughWater) และกะละมัง (BasinWater) หรือภาชนะอื่นที่สืบทอด WaterReceiver
// ไม่ผูกกับระบบหยิบของ ใช้ได้กับ XR Grab Interactable ที่ใส่ไว้บนขันอยู่แล้ว
public class DipperPour : MonoBehaviour
{
    [System.Serializable]
    public class PourTarget
    {
        [Tooltip("Trigger กล่องเหนือปากภาชนะ สูงขึ้นไป ~30 ซม.")]
        public Collider area;
        public WaterReceiver receiver;
        [Tooltip("ขันเต็ม 1 ขัน = เติมภาชนะนี้ได้กี่ส่วน (ราง 0.15 ≈ 7 ขัน · กะละมัง 0.35 ≈ 3 ขัน)")]
        public float amountPerScoop = 0.15f;
    }

    [Tooltip("จุดกลางก้นขัน (สร้าง empty เป็นลูกของขัน วางไว้ในก้นขัน)")]
    public Transform bowlPoint;
    [Tooltip("Trigger ที่ครอบผิวน้ำในโอ่ง (SM_TK_WaterJar)")]
    public Collider jarWater;

    [Header("Where the water can go")]
    public PourTarget[] targets;

    [Header("Legacy (ใช้แทน targets ได้ ถ้าตั้งไว้แล้วในฉาก)")]
    public Collider troughPourArea;
    public WashTroughWater trough;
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
            Pour(p, d);
        }

        if (waterInDipper != null) waterInDipper.SetActive(water > 0.05f);
        if (pourStream != null && pourStream.isPlaying != pouring) { if (pouring) pourStream.Play(); else pourStream.Stop(); }
    }

    void Pour(Vector3 p, float d)
    {
        if (targets != null)
            foreach (var t in targets)
                if (t != null && t.area != null && t.receiver != null && t.area.bounds.Contains(p))
                { t.receiver.AddWater(d * t.amountPerScoop); return; }

        if (trough != null && troughPourArea != null && troughPourArea.bounds.Contains(p))
            trough.AddWater(d * scoopAmount);
    }
}
