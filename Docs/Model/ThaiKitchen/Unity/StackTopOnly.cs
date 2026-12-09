using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// จาน/ชามซ้อน: หยิบได้ทีละใบจากใบบนสุดเท่านั้น
// ใส่สคริปต์นี้ที่ตัวชั้น/จุดวาง แล้วลากจานเรียงจากใบล่างสุด → บนสุด ลงใน items
// ใบที่ยังอยู่ในกอง (ใกล้ตำแหน่งเดิม) แต่มีใบอื่นทับอยู่ = ปิดการหยิบ · หยิบใบบนออก → ใบถัดลงไปหยิบได้
// วางจานคืนใกล้ตำแหน่งเดิม = กลับเข้ากอง (ใช้ XR Socket ช่วยดูดเข้าที่ก็ได้)
public class StackTopOnly : MonoBehaviour
{
    [Tooltip("เรียงจากใบล่างสุด → บนสุด")]
    public List<XRGrabInteractable> items = new List<XRGrabInteractable>();
    [Tooltip("ห่างจากตำแหน่งเดิมเกินเท่านี้ (ม.) = ถือว่าออกจากกองแล้ว")]
    public float leaveDistance = 0.06f;

    readonly List<Vector3> slots = new List<Vector3>();   // ตำแหน่งเดิม (local ของ transform นี้)

    void Start()
    {
        slots.Clear();
        foreach (var it in items) slots.Add(it != null ? transform.InverseTransformPoint(it.transform.position) : Vector3.zero);
        Refresh();
    }

    void Update() => Refresh();

    bool InStack(int i)
    {
        var it = items[i];
        if (it == null || it.isSelected) return false;
        return Vector3.Distance(transform.TransformPoint(slots[i]), it.transform.position) < leaveDistance;
    }

    void Refresh()
    {
        int top = -1;
        for (int i = items.Count - 1; i >= 0; i--) if (InStack(i)) { top = i; break; }

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (it == null || it.isSelected) continue;               // ใบที่ถืออยู่ ไม่ยุ่ง
            bool buried = InStack(i) && i != top;                    // อยู่ในกองแต่มีใบทับ
            if (it.enabled == buried) it.enabled = !buried;
            var rb = it.GetComponent<Rigidbody>();
            if (rb != null && buried) rb.isKinematic = true;         // กันกองจานล้ม
        }
    }
}
