using UnityEngine;
using UnityEngine.AI;

// ไก่เดินเล่นในลาน: สุ่มจุดในกล่อง yardArea → เดินไป → หยุด (ยืนเฉย ๆ หรือก้มจิก) → สุ่มจุดใหม่
// ต้องมี: NavMeshAgent + Animator (Controller ที่มีพารามิเตอร์ float "Speed" และ trigger "Peck")
// yardArea = BoxCollider (Is Trigger) ที่ครอบลานไก่ · NavMesh ต้อง bake เฉพาะพื้นในรั้ว
[RequireComponent(typeof(NavMeshAgent))]
public class ChickenWander : MonoBehaviour
{
    public BoxCollider yardArea;
    public Animator animator;
    [Tooltip("ความเร็วเดิน (ม./วินาที) ไก่จริง ~0.3–0.5")]
    public float walkSpeed = 0.35f;
    public Vector2 pauseSeconds = new Vector2(1.5f, 5f);
    [Range(0f, 1f)] public float peckChance = 0.6f;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int PeckId = Animator.StringToHash("Peck");

    NavMeshAgent agent;
    float waitUntil;
    bool waiting;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = walkSpeed;
        agent.angularSpeed = 360f;
        agent.acceleration = 4f;
        agent.stoppingDistance = 0.05f;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void Start() => PickNewTarget();

    void Update()
    {
        if (animator != null) animator.SetFloat(SpeedId, agent.velocity.magnitude);

        if (waiting)
        {
            if (Time.time >= waitUntil) { waiting = false; PickNewTarget(); }
            return;
        }

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.02f)
        {
            waiting = true;
            waitUntil = Time.time + Random.Range(pauseSeconds.x, pauseSeconds.y);
            if (animator != null && Random.value < peckChance) animator.SetTrigger(PeckId);
        }
    }

    void PickNewTarget()
    {
        if (yardArea == null) return;
        Bounds b = yardArea.bounds;
        for (int i = 0; i < 10; i++)
        {
            var p = new Vector3(Random.Range(b.min.x, b.max.x), b.center.y, Random.Range(b.min.z, b.max.z));
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }
}
