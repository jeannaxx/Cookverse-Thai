using UnityEngine;

// อั้งโล่จุดไฟด้วยพัดวีไฟ: โบกพัดใส่ช่องลมจนสะสมครบ igniteSeconds → เตาติด (ไฟระดับเดียวคงที่)
// ใช้ระบบความร้อนเดิมของ GasStove.cs: ยังไม่ติด = SetLevel(0) · ติดแล้ว = SetLevel(litLevel)
// ไม่มีปุ่มปรับไฟ · ผู้เล่นหยุดการสุกด้วยการยกกระทะลงจากเตา (PanContents หยุดสะสมความร้อนเอง)
// ใส่สคริปต์นี้ที่อั้งโล่แต่ละลูก (SM_TK_AngLoStove_01 / _02)
public class FanIgniteStove : MonoBehaviour, IMissionResettable
{
    [Header("Required")]
    public GasStove stove;                 // ใช้ logic ความร้อนเดิม (ไม่ต้องมี XRKnob)
    [Tooltip("Trigger หน้าช่องลมด้านล่างของเตา")]
    public Collider ventZone;
    [Tooltip("จุดกลางใบพัด (empty ลูกของ SM_TK_FireFan)")]
    public Transform fanBlade;

    [Header("Tuning")]
    [Tooltip("ความเร็วใบพัดขั้นต่ำที่นับว่าโบก (ม./วินาที)")]
    public float minFanSpeed = 0.8f;
    [Tooltip("ต้องโบกสะสมกี่วินาทีเตาถึงติด")]
    public float igniteSeconds = 3f;
    [Tooltip("ระดับไฟเมื่อจุดติด (2 = ไฟกลางของ GasStove)")]
    public int litLevel = 2;
    [Tooltip("หยุดโบกระหว่างจุดแล้ว ความคืบหน้าลดลงต่อวินาที")]
    public float decayPerSecond = 0.5f;

    [Header("Visuals")]
    public Renderer coalsRenderer;         // SM_TK_AngLo_0X_Coals (วัสดุ MAT_TK_CoalGlow ช่องที่ 2)
    public Transform flame;                // SM_TK_AngLo_0X_Flame
    public float litFlameScaleZ = 0.5f;
    public ParticleSystem sparks;
    public AudioSource fireLoop;

    public bool IsLit { get; private set; }
    public float IgniteProgress { get; private set; }   // 0..1

    Vector3 lastFanPos;
    MaterialPropertyBlock mpb;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void Start() { if (fanBlade) lastFanPos = fanBlade.position; ApplyVisuals(); }

    void Update()
    {
        if (IsLit || fanBlade == null || ventZone == null) return;

        Vector3 p = fanBlade.position;
        float speed = (p - lastFanPos).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
        lastFanPos = p;

        bool fanning = speed > minFanSpeed && ventZone.bounds.Contains(p);
        if (fanning)
        {
            IgniteProgress = Mathf.Min(1f, IgniteProgress + Time.deltaTime / Mathf.Max(0.1f, igniteSeconds));
            if (sparks != null && !sparks.isPlaying) sparks.Play();
        }
        else
        {
            IgniteProgress = Mathf.Max(0f, IgniteProgress - decayPerSecond * Time.deltaTime);
            if (sparks != null && sparks.isPlaying) sparks.Stop();
        }

        if (IgniteProgress >= 1f) Light();
        ApplyVisuals();
    }

    public void Light()
    {
        IsLit = true; IgniteProgress = 1f;
        if (stove != null) stove.SetLevel(litLevel);
        if (sparks != null) sparks.Stop();
        if (fireLoop != null) fireLoop.Play();
        ApplyVisuals();
    }

    public void ResetForMission()
    {
        IsLit = false; IgniteProgress = 0f;
        if (stove != null) stove.SetLevel(0);
        if (fireLoop != null) fireLoop.Stop();
        ApplyVisuals();
    }

    void ApplyVisuals()
    {
        float glow = IsLit ? 1f : Mathf.Lerp(0.05f, 0.7f, IgniteProgress);
        if (coalsRenderer != null)
        {
            mpb ??= new MaterialPropertyBlock();
            coalsRenderer.GetPropertyBlock(mpb, 1);
            mpb.SetColor(EmissionId, new Color(1f, 0.35f, 0.05f) * (glow * 4f));
            coalsRenderer.SetPropertyBlock(mpb, 1);
        }
        if (flame != null)
        {
            Vector3 s = flame.localScale; s.z = IsLit ? litFlameScaleZ : 0f; flame.localScale = s;
        }
    }
}
