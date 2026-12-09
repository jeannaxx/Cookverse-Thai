using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// ตู้เย็นของบ้านไทย (โมเดลจาก Blender: SM_TK_Fridge_Door จุดหมุนอยู่ที่บานพับแล้ว)
// - จับ/กดที่บานประตู → เปิด · จับอีกครั้ง → ปิด
// - เปิดแล้วมีไอเย็นไหลออกมาด้านหน้าและไหลลงพื้น (ParticleSystem) · ปิดแล้วไอค่อย ๆ หาย
// - ทิศเปิดคำนวณเอง: ขอบนอกของบานต้องหมุนออกไปทางหน้าตู้
// ตั้งค่าโดย Tools › Cookverse Thai › M1 › Fit Kitchen To Thai House
public class HouseFridge : MonoBehaviour, IMissionResettable
{
    [SerializeField] private Transform door;
    [SerializeField] private Transform body;
    [SerializeField] private XRSimpleInteractable doorInteractable;
    [SerializeField] private ParticleSystem mist;
    [SerializeField] private float openAngle = 105f;
    [SerializeField] private float swingSeconds = 0.5f;
    [SerializeField] private float toggleCooldown = 0.5f;

    private Quaternion closedRotation;
    private float sign = 1f;
    private float current;          // 0 = ปิด, 1 = เปิด
    private Coroutine routine;
    private float lastToggle = float.NegativeInfinity;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (door == null) return;
        closedRotation = door.localRotation;
        sign = PickOpenSign();
        if (mist != null) mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnEnable()
    {
        if (doorInteractable != null) doorInteractable.selectEntered.AddListener(OnDoorSelected);
    }

    private void OnDisable()
    {
        if (doorInteractable != null) doorInteractable.selectEntered.RemoveListener(OnDoorSelected);
    }

    private void OnDoorSelected(SelectEnterEventArgs args)
    {
        if (Time.time - lastToggle < toggleCooldown) return;
        lastToggle = Time.time;
        SetOpen(!IsOpen);
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (door == null) return;
        IsOpen = open;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Swing(open ? 1f : 0f));
        if (mist != null)
        {
            if (open) mist.Play(true);
            else mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private IEnumerator Swing(float target)
    {
        while (!Mathf.Approximately(current, target))
        {
            current = Mathf.MoveTowards(current, target, Time.deltaTime / Mathf.Max(0.01f, swingSeconds));
            Apply(Mathf.SmoothStep(0f, 1f, current));
            yield return null;
        }
        Apply(target);
        routine = null;
    }

    private void Apply(float t)
    {
        // หมุนรอบแกนตั้งของโลก (บานพับตั้งตรง) ที่จุดหมุนของบาน
        Quaternion worldClosed = (door.parent != null ? door.parent.rotation : Quaternion.identity) * closedRotation;
        Quaternion world = Quaternion.AngleAxis(sign * openAngle * t, Vector3.up) * worldClosed;
        door.rotation = world;
    }

    // เลือกทิศที่ทำให้กลางบานออกห่างจากกลางตัวตู้มากที่สุด (เปิดออกด้านหน้า ไม่หมุนเข้าตู้)
    private float PickOpenSign()
    {
        var doorRenderer = door.GetComponent<Renderer>();
        Vector3 doorCenter = doorRenderer != null ? doorRenderer.bounds.center : door.position;
        Vector3 bodyCenter = body != null && body.GetComponent<Renderer>() != null ? body.GetComponent<Renderer>().bounds.center : door.position;
        Vector3 arm = doorCenter - door.position; arm.y = 0f;
        Vector3 front = doorCenter - bodyCenter; front.y = 0f;
        Vector3 plus = Quaternion.AngleAxis(60f, Vector3.up) * arm;
        Vector3 minus = Quaternion.AngleAxis(-60f, Vector3.up) * arm;
        return Vector3.Dot(plus, front) >= Vector3.Dot(minus, front) ? 1f : -1f;
    }

    public void ResetForMission()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        IsOpen = false;
        current = 0f;
        if (door != null) door.localRotation = closedRotation;
        if (mist != null) mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
