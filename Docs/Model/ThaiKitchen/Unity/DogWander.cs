using UnityEngine;
using UnityEngine.AI;

// หมาไทยหลังอานเฝ้าบ้าน: "แล้วแต่ใจหมา", คือสุ่มอารมณ์ทำเองทั้งหมด
//   เดินเล่น · วิ่งพล่าน (zoomies) · ดมพื้น · นั่ง · นอน · เดินไปเฝ้าประตูแล้วเห่า · เข้ามาหาผู้เล่นแล้วนั่งกระดิกหาง
// พลังงาน (energy): วิ่งแล้วลดลง นอนหรือนั่งแล้วฟื้น ช่วยกำหนดว่าตอนนั้นอยากวิ่งหรืออยากนอน
// ต้องมี: NavMeshAgent + Animator (Controller AC_Dog)
//   float "Speed"  → Blend Tree: Idle 0 · Walk 1.1 · Trot 2.2 · Run 4.5 (ม./วินาที)
//   int   "Pose"   → 0 ยืน · 1 นั่ง · 2 นอน
//   bool  "Sniff"  · trigger "Bark"
// yardArea = BoxCollider (Is Trigger) ครอบพื้นที่ที่ให้หมาเดินได้ · NavMesh ต้อง bake เฉพาะพื้นในรั้ว
[RequireComponent(typeof(NavMeshAgent))]
public class DogWander : MonoBehaviour
{
    public BoxCollider yardArea;
    public Animator animator;
    [Tooltip("XR Main Camera หรือ XR Origin ของผู้เล่น")]
    public Transform player;
    [Tooltip("จุดเฝ้า เช่น หน้าประตูรั้ว หรือเชิงบันได")]
    public Transform[] guardPoints;

    [Header("ความเร็ว (ม./วินาที)")]
    public float walkSpeed = 1.1f;
    public float trotSpeed = 2.2f;
    public float runSpeed = 4.5f;

    [Header("นิสัย")]
    [Tooltip("ระยะที่หมาเห็นผู้เล่นแล้วอาจเดินเข้ามาหา")]
    public float greetRadius = 6f;
    public float greetStopDistance = 1.2f;
    [Tooltip("เวลาพักอย่างน้อยก่อนจะเข้าหาผู้เล่นอีกครั้ง (วินาที)")]
    public float greetCooldown = 25f;

    [Header("เสียง (ไม่ใส่ก็ได้)")]
    public AudioSource audioSource;
    public AudioClip[] barkClips;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int PoseId = Animator.StringToHash("Pose");
    static readonly int SniffId = Animator.StringToHash("Sniff");
    static readonly int BarkId = Animator.StringToHash("Bark");

    enum Mood { Idle, Wander, Zoomies, Sniff, Sit, Lie, Guard, Greet }

    NavMeshAgent agent;
    Mood mood;
    float moodUntil;
    float energy = 0.8f;
    float nextGreet;
    int barksLeft;
    float nextBarkTime;
    bool arrived;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.angularSpeed = 540f;
        agent.acceleration = 8f;
        agent.stoppingDistance = 0.2f;
        agent.autoBraking = true;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void Start() => ChooseMood();

    void Update()
    {
        float v = agent.velocity.magnitude;
        if (animator != null) animator.SetFloat(SpeedId, v);

        // พลังงาน: วิ่งแล้วเหนื่อย พักแล้วฟื้น
        float drain = mood == Mood.Zoomies ? 0.09f : v > 0.2f ? 0.01f : 0f;
        float rest = mood == Mood.Lie ? 0.06f : mood == Mood.Sit ? 0.03f : 0.01f;
        energy = Mathf.Clamp01(energy - drain * Time.deltaTime + (v < 0.1f ? rest * Time.deltaTime : 0f));

        // เห็นผู้เล่นใกล้ ๆ: บางทีก็เข้ามาหา (ไม่ทิ้งงีบถ้าง่วงมาก)
        if (player != null && mood != Mood.Greet && Time.time > nextGreet && !(mood == Mood.Lie && energy < 0.5f))
        {
            Vector3 d = player.position - transform.position; d.y = 0;
            if (d.magnitude < greetRadius && Random.value < 0.25f * Time.deltaTime)
                SetMood(Mood.Greet, Random.Range(6f, 12f));
        }

        switch (mood)
        {
            case Mood.Wander:
            case Mood.Zoomies:
                if (ReachedDestination())
                {
                    if (mood == Mood.Zoomies && energy > 0.25f && Time.time < moodUntil) GoTo(RandomPointInYard(), runSpeed);
                    else ChooseMood();
                }
                break;

            case Mood.Guard:
                if (!arrived && ReachedDestination())
                {
                    arrived = true;
                    FaceDirection(transform.forward);
                    barksLeft = Random.Range(1, 4);
                    nextBarkTime = Time.time + 0.5f;
                }
                if (arrived && barksLeft > 0 && Time.time >= nextBarkTime) { Bark(); barksLeft--; nextBarkTime = Time.time + Random.Range(0.6f, 1.2f); }
                if (Time.time > moodUntil) ChooseMood();
                break;

            case Mood.Greet:
                if (player == null) { ChooseMood(); break; }
                Vector3 to = player.position - transform.position; to.y = 0;
                if (to.magnitude > greetStopDistance + 0.3f)
                {
                    agent.speed = to.magnitude > 4f ? trotSpeed : walkSpeed;
                    if (!agent.pathPending && Time.frameCount % 15 == 0 && NavMesh.SamplePosition(player.position, out var hit, 1.5f, NavMesh.AllAreas))
                        agent.SetDestination(hit.position);
                    SetPose(0);
                }
                else
                {
                    agent.ResetPath();
                    FaceDirection(to);
                    SetPose(1); // นั่งมองหน้าผู้เล่น (หางกระดิกจากคลิป Sit)
                }
                if (Time.time > moodUntil) { nextGreet = Time.time + greetCooldown; ChooseMood(); }
                break;

            default: // Idle / Sniff / Sit / Lie: อยู่กับที่จนหมดเวลา
                if (Time.time > moodUntil) ChooseMood();
                break;
        }
    }

    // ---------- แล้วแต่ใจหมา ----------
    void ChooseMood()
    {
        // น้ำหนักความอยาก: เหนื่อยแล้วอยากนอน มีแรงแล้วอยากวิ่ง
        float wWander = 3f;
        float wZoom = energy > 0.6f ? 1.2f * energy : 0f;
        float wSniff = 2f;
        float wIdle = 1.5f;
        float wSit = 1.2f + (1f - energy);
        float wLie = 0.4f + 2.5f * (1f - energy);
        float wGuard = guardPoints != null && guardPoints.Length > 0 ? 1f : 0f;
        float total = wWander + wZoom + wSniff + wIdle + wSit + wLie + wGuard;
        float r = Random.value * total;

        if ((r -= wWander) < 0) { SetMood(Mood.Wander, 20f); GoTo(RandomPointInYard(), Random.value < 0.25f ? trotSpeed : walkSpeed); }
        else if ((r -= wZoom) < 0) { SetMood(Mood.Zoomies, Random.Range(4f, 8f)); GoTo(RandomPointInYard(), runSpeed); }
        else if ((r -= wSniff) < 0) { SetMood(Mood.Sniff, Random.Range(3f, 7f)); }
        else if ((r -= wIdle) < 0) { SetMood(Mood.Idle, Random.Range(2f, 5f)); }
        else if ((r -= wSit) < 0) { SetMood(Mood.Sit, Random.Range(5f, 12f)); }
        else if ((r -= wLie) < 0) { SetMood(Mood.Lie, Random.Range(10f, 30f)); }
        else
        {
            SetMood(Mood.Guard, Random.Range(6f, 12f));
            var g = guardPoints[Random.Range(0, guardPoints.Length)];
            GoTo(g.position, trotSpeed);
        }
    }

    void SetMood(Mood m, float seconds)
    {
        mood = m;
        moodUntil = Time.time + seconds;
        arrived = false;
        if (m != Mood.Wander && m != Mood.Zoomies && m != Mood.Guard && m != Mood.Greet) agent.ResetPath();
        SetPose(m == Mood.Sit ? 1 : m == Mood.Lie ? 2 : 0);
        if (animator != null) animator.SetBool(SniffId, m == Mood.Sniff);
        if (m == Mood.Idle && Random.value < 0.15f) Bark();
    }

    // ---------- ตัวช่วย ----------
    void GoTo(Vector3 p, float speed)
    {
        agent.speed = speed;
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
    }

    bool ReachedDestination() =>
        !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f;

    Vector3 RandomPointInYard()
    {
        if (yardArea == null) return transform.position + Random.insideUnitSphere * 5f;
        Bounds b = yardArea.bounds;
        for (int i = 0; i < 10; i++)
        {
            var p = new Vector3(Random.Range(b.min.x, b.max.x), b.center.y, Random.Range(b.min.z, b.max.z));
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return hit.position;
        }
        return transform.position;
    }

    void SetPose(int pose)
    {
        if (animator != null) animator.SetInteger(PoseId, pose);
    }

    void FaceDirection(Vector3 dir)
    {
        dir.y = 0;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime);
    }

    void Bark()
    {
        if (animator != null) animator.SetTrigger(BarkId);
        if (audioSource != null && barkClips != null && barkClips.Length > 0)
            audioSource.PlayOneShot(barkClips[Random.Range(0, barkClips.Length)]);
    }
}
