using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// ผักในสวน: จับแล้วต้อง "ดึง" ให้มือขยับเกินระยะก่อน ผักถึงหลุดจากต้น (กันมือปัดโดนแล้วหลุดเอง)
// - ระหว่างดึง ผักยังติดต้น ขยับตามมือนิดหน่อยและสั่นเบา ๆ (รู้สึกตึง)
// - เกินระยะ: หลุดเข้ามือ มือสั่น มีเสียง (ถ้าใส่) · ผักที่ถอน (ตะไคร้ ข่า) มีเศษดินร่วง
// - ปล่อยมือก่อนหลุด: ผักกลับที่เดิมบนต้น
// โหมด Up = ต้องยกมือขึ้น (ถอน) · Down = ต้องดึงลง (บวบห้อยจากซุ้ม) · Any = ทิศไหนก็ได้
// เริ่มรอบใหม่: IngredientIdentity.ResetIngredient เรียก ResetPull ให้กลับไปติดต้นอีกครั้ง
[RequireComponent(typeof(XRGrabInteractable))]
public class GardenPickPull : MonoBehaviour
{
    public enum PullMode { Any, Up, Down }

    [SerializeField, Tooltip("ระยะที่มือต้องดึง (เมตร)")] private float pullDistance = 0.03f;
    [SerializeField] private PullMode mode = PullMode.Any;
    [SerializeField, Tooltip("เศษดินร่วงตอนถอน")] private bool dirtBurst;
    [SerializeField] private AudioClip snapClip;
    [SerializeField, Range(0f, 1f), Tooltip("ระหว่างดึง ผักขยับตามมือกี่ส่วน")] private float follow = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly Color DirtColor = new(0.30f, 0.20f, 0.12f);

    private XRGrabInteractable grab;
    private Transform hand;
    private IXRSelectInteractor interactor;
    private Vector3 anchorPos, handStart;
    private Quaternion anchorRot;
    private bool detached;

    public bool Detached => detached;

    public void Configure(float distance, PullMode pullMode, bool dirt)
    {
        pullDistance = distance;
        mode = pullMode;
        dirtBurst = dirt;
    }

    private void Awake() => grab = GetComponent<XRGrabInteractable>();

    private void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrab);
        grab.selectExited.AddListener(OnRelease);
    }

    private void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnGrab);
        grab.selectExited.RemoveListener(OnRelease);
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        if (detached) return;
        interactor = args.interactorObject;
        hand = interactor.GetAttachTransform(grab);
        anchorPos = transform.position;
        anchorRot = transform.rotation;
        handStart = hand.position;
        grab.trackPosition = false;          // ยังไม่ให้ตามมือ จนกว่าจะดึงหลุด
        grab.trackRotation = false;
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        if (detached || grab.isSelected) return;
        transform.SetPositionAndRotation(anchorPos, anchorRot);
        hand = null;
        interactor = null;
    }

    private void Update()
    {
        if (detached || hand == null || !grab.isSelected) return;

        Vector3 d = hand.position - handStart;
        float amount = mode switch
        {
            PullMode.Up => d.y,
            PullMode.Down => -d.y,
            _ => d.magnitude,
        };
        float t = Mathf.Clamp01(amount / pullDistance);
        Vector3 offset = Vector3.ClampMagnitude(d, pullDistance) * follow;
        transform.SetPositionAndRotation(anchorPos + offset + Random.insideUnitSphere * (0.002f * t), anchorRot);

        if (amount >= pullDistance) Detach();
    }

    private void Detach()
    {
        detached = true;
        grab.trackPosition = true;
        grab.trackRotation = true;

        if (interactor is XRBaseInputInteractor input) input.SendHapticImpulse(0.5f, 0.08f);
        if (snapClip != null) AudioSource.PlayClipAtPoint(snapClip, anchorPos, 0.8f);
        if (dirtBurst) SpawnDirt(anchorPos);
    }

    public void ResetPull()
    {
        detached = false;
        hand = null;
        interactor = null;
        if (grab == null) grab = GetComponent<XRGrabInteractable>();
        grab.trackPosition = true;
        grab.trackRotation = true;
    }

    // เศษดิน 6 ก้อนเล็ก กระเด็นขึ้นแล้วร่วง หายไปใน 1 วินาที (ไม่มี collider ไม่กวนของอื่น)
    private static void SpawnDirt(Vector3 at)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor(BaseColorId, DirtColor);
        for (int i = 0; i < 6; i++)
        {
            var bit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bit.name = "DirtBit";
            Destroy(bit.GetComponent<Collider>());
            bit.transform.position = at + Random.insideUnitSphere * 0.02f;
            bit.transform.rotation = Random.rotation;
            bit.transform.localScale = Vector3.one * Random.Range(0.006f, 0.012f);
            bit.GetComponent<Renderer>().SetPropertyBlock(block);
            var rb = bit.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            rb.linearVelocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 0.9f), Random.Range(-0.3f, 0.3f));
            Destroy(bit, 1.0f);
        }
    }
}
