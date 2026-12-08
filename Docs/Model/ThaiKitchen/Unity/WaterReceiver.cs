using UnityEngine;

// ภาชนะที่รับน้ำได้ (รางล้าง กะละมัง ...) · DipperPour / BasinWater เทน้ำใส่ผ่าน AddWater
public abstract class WaterReceiver : MonoBehaviour
{
    // amount = สัดส่วนของภาชนะนี้ตอนเต็ม (0..1)
    public abstract void AddWater(float amount);
}
