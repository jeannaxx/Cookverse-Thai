using System.Collections.Generic;
using UnityEngine;

// ไก่เดินเล่นในลาน (ไม่ต้องใช้ NavMesh)
// เดินไปจิกไป: เดินสั้น ๆ ไปจุดใกล้ ๆ ในกล่อง yardArea (Transform เปล่า: ตำแหน่ง/หมุน = กลางลาน, scale = ขนาดลาน)
// → หยุดก้มจิกแป๊บหนึ่ง → เดินต่อ
// - เดินไปพร้อมกับเลี้ยว ค่อย ๆ เร่ง/ผ่อนความเร็ว · จังหวะก้าวตามความเร็วจริง
// - ไม่เลือกจุดที่ทางเดินชน Collider (เสาเรือน รั้ว สุ่มไก่ ถาดอาหาร) · ตรวจ 2 ระดับ: ระดับเท้า และระดับตัว
// - ไม่เดินซ้อนไก่ตัวอื่น: ไม่เลือกจุดที่ใกล้ไก่ตัวอื่น/จุดหมายของตัวอื่น และหลบเมื่อมีไก่อยู่ข้างหน้า
// - เท้าติดพื้น: ยิง ray ลงแล้วใช้จุดต่ำสุดที่โดน (ไม่ไปเกาะบนหลังคาสุ่ม)
// - walker = false: ยืนอยู่กับที่ สลับยืน/จิก (ไก่ในสุ่ม)
// Animator ต้องมีพารามิเตอร์ float "Speed" และ trigger "Peck" (AC_Chicken)
public class ChickenWalk : MonoBehaviour
{
    public Transform yardArea;
    public Animator animator;
    public bool walker = true;
    [Tooltip("ความเร็วเดิน (ม./วินาที) ตรงกับก้าวในท่า Walk ที่ ~0.35")]
    public float walkSpeed = 0.35f;
    [Tooltip("องศา/วินาที ตอนเลี้ยว")]
    public float turnSpeed = 150f;
    public float acceleration = 0.8f;
    [Tooltip("หยุดจิกนานเท่าไร (วินาที)")]
    public Vector2 pauseSeconds = new Vector2(0.8f, 2.2f);
    [Range(0f, 1f)] public float peckChance = 0.85f;
    [Tooltip("เดินแต่ละช่วงไกลเท่าไร (ม.) ก่อนหยุดจิก")]
    public Vector2 forageStep = new Vector2(0.4f, 1.4f);
    [Tooltip("ความสูงที่ใช้ตรวจของขวาง (ระดับตัวไก่)")]
    public float bodyHeight = 0.18f;
    [Tooltip("ระยะห่างขั้นต่ำจากไก่ตัวอื่น (ม.)")]
    public float personalSpace = 0.5f;
    [Tooltip("มุมเพิ่มให้หัวของโมเดลชี้ไปทางที่เดิน: 0 = หัวหันไป +Z ของตัวแม่")]
    public float modelYawOffset = 0f;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int PeckId = Animator.StringToHash("Peck");
    static readonly List<ChickenWalk> All = new List<ChickenWalk>();

    Vector3 target;
    bool moving;
    float waitUntil;
    float speed;

    // ทิศที่หัวไก่หันอยู่จริง
    Vector3 Facing => Quaternion.Euler(0f, -modelYawOffset, 0f) * transform.forward;
    // จุดที่ไก่ตัวนี้จะไปอยู่ (ใช้ให้ตัวอื่นหลบ)
    Vector3 Claim => moving ? target : transform.position;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void Start()
    {
        SnapToGround();
        // เริ่มไม่พร้อมกัน ท่าไม่ซิงก์กันทุกตัว
        waitUntil = Time.time + Random.Range(0.2f, pauseSeconds.y);
        if (animator != null) animator.Update(Random.Range(0f, 1f));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float wanted = 0f;

        if (moving)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.08f)
            {
                Arrive();
            }
            else
            {
                // เลี้ยวไปหาเป้าหมายทีละนิด
                Quaternion look = Quaternion.LookRotation(to / dist, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);

                // เดินช้าลงตอนต้องเลี้ยวมาก และตอนใกล้ถึง
                float angle = Vector3.Angle(Facing, to);
                wanted = walkSpeed * Mathf.Clamp01(1f - angle / 120f) * Mathf.Clamp01(dist / 0.3f + 0.3f);

                if (Blocked(Facing, speed * dt + 0.15f) || ChickenAhead())
                    Arrive(shortPause: true);   // มีของ/ไก่ขวาง: หยุดสั้น ๆ แล้วสุ่มทางใหม่
            }
        }
        else if (Time.time >= waitUntil)
        {
            if (walker && TryPickTarget()) moving = true;
            else Wait();
        }

        speed = Mathf.MoveTowards(speed, moving ? wanted : 0f, acceleration * dt);
        if (speed > 0.001f)
        {
            transform.position += Facing * (speed * dt);
            SnapToGround();
        }

        if (animator != null)
        {
            animator.SetFloat(SpeedId, speed);
            // ให้จังหวะก้าวตรงกับความเร็วจริง (เท้าไม่ไถล)
            animator.speed = speed > 0.05f ? Mathf.Clamp(speed / walkSpeed, 0.6f, 1.2f) : 1f;
        }
    }

    void Arrive(bool shortPause = false)
    {
        moving = false;
        if (shortPause) waitUntil = Time.time + Random.Range(0.4f, 1.2f);
        else Wait();
    }

    void Wait()
    {
        float pause = Random.Range(pauseSeconds.x, pauseSeconds.y);
        if (animator != null && Random.value < peckChance)
        {
            animator.SetTrigger(PeckId);
            pause = Mathf.Max(pause, 1.6f);   // ท่าจิกยาว 1.5 วิ: ให้จิกจบก่อนออกเดิน ไม่ไถลไปขณะก้ม
        }
        waitUntil = Time.time + pause;
    }

    bool TryPickTarget()
    {
        if (yardArea == null) return false;
        for (int i = 0; i < 16; i++)
        {
            // จุดใกล้ ๆ รอบตัว (เดินไปจิกไป) · ถ้าลองหลายรอบแล้วไม่ได้ ค่อยสุ่มทั้งลาน
            Vector3 p;
            if (i < 10)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-100f, 100f), 0f) * Facing;
                p = transform.position + dir * Random.Range(forageStep.x, forageStep.y);
                Vector3 local = yardArea.InverseTransformPoint(p);
                if (Mathf.Abs(local.x) > 0.5f || Mathf.Abs(local.z) > 0.5f) continue;   // นอกลาน
            }
            else
            {
                p = yardArea.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f)));
            }
            p.y = transform.position.y;
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.magnitude < 0.3f) continue;                       // ไม่เดินแค่ครึ่งก้าว
            if (Blocked(d.normalized, d.magnitude)) continue;       // ทางเดินมีของขวาง
            if (NearOtherChicken(p)) continue;                      // จุดหมายชิดไก่ตัวอื่น
            target = p;
            return true;
        }
        return false;
    }

    // ตรวจของขวาง 2 ระดับ: เท้า (ถาดอาหาร ขอบแปลง) และตัว (เสา สุ่ม รั้ว)
    bool Blocked(Vector3 dir, float dist)
    {
        Vector3 basePos = transform.position;
        return Physics.Raycast(basePos + Vector3.up * 0.04f, dir, dist, ~0, QueryTriggerInteraction.Ignore)
            || Physics.Raycast(basePos + Vector3.up * bodyHeight, dir, dist, ~0, QueryTriggerInteraction.Ignore);
    }

    bool NearOtherChicken(Vector3 p)
    {
        foreach (var c in All)
        {
            if (c == this) continue;
            if (Flat(c.transform.position - p) < personalSpace) return true;
            if (Flat(c.Claim - p) < personalSpace) return true;
        }
        return false;
    }

    // มีไก่ตัวอื่นอยู่ข้างหน้าในระยะใกล้ (ภายในกรวย ~60°)
    bool ChickenAhead()
    {
        Vector3 f = Facing;
        foreach (var c in All)
        {
            if (c == this) continue;
            Vector3 d = c.transform.position - transform.position;
            d.y = 0f;
            float m = d.magnitude;
            if (m < personalSpace * 0.8f && m > 0.001f && Vector3.Dot(f, d / m) > 0.5f) return true;
        }
        return false;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    void SnapToGround()
    {
        Vector3 o = transform.position + Vector3.up * 0.6f;
        var hits = Physics.RaycastAll(o, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return;
        float y = float.MaxValue;
        foreach (var h in hits)
            if (h.point.y < y) y = h.point.y;
        var p = transform.position;
        p.y = y;
        transform.position = p;
    }
}
