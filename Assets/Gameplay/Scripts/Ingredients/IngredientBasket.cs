using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// ตะกร้าเก็บผัก: เด็ดกะเพรา/พริกปล่อยลงตะกร้า → ของติดไปกับตะกร้า ถือขึ้นครัวได้รอบเดียว
// - ของที่ปล่อยในช่องด้านใน (inside = BoxCollider แบบ Trigger) จะถูกตรึงเป็นลูกของตะกร้า
// - หยิบของออกจากตะกร้าได้ตามปกติ ปล่อยแล้วตกตามฟิสิกส์ (ถ้าปล่อยในตะกร้าอีกก็กลับเข้าตะกร้า)
// - ใส่ตะกร้าแล้วนับเข้าภารกิจทันที (ยังไม่รับภารกิจ: นับให้เองเมื่อถึงขั้นเก็บผัก)
[RequireComponent(typeof(Rigidbody))]
public class IngredientBasket : MonoBehaviour
{
    [SerializeField] private BoxCollider inside;

    private class Held
    {
        public Transform originalParent;
        public XRGrabInteractable grab;
        public Collider[] colliders;
    }

    private readonly Dictionary<IngredientIdentity, Held> held = new();
    private readonly List<IngredientIdentity> leaving = new();
    private Collider[] basketColliders;
    private Rigidbody body;
    private Vector3 startPos;
    private Quaternion startRot;

    public int Count => held.Count;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        basketColliders = GetComponentsInChildren<Collider>(true);
        startPos = transform.position;
        startRot = transform.rotation;
    }

    private void OnTriggerStay(Collider other)
    {
        if (inside == null || !inside.bounds.Intersects(other.bounds)) return;
        IngredientIdentity ing = other.GetComponentInParent<IngredientIdentity>();
        if (ing == null && other.attachedRigidbody != null) ing = other.attachedRigidbody.GetComponent<IngredientIdentity>();
        if (ing == null || held.ContainsKey(ing) || ing.IsResetting) return;
        if (!inside.bounds.Contains(ing.transform.position) && !inside.bounds.Contains(other.bounds.center)) return;
        var grab = ing.GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected) return;   // ยังถืออยู่: รอปล่อยก่อน
        Capture(ing, grab);
    }

    private void Capture(IngredientIdentity ing, XRGrabInteractable grab)
    {
        var rb = ing.GetComponent<Rigidbody>();
        if (rb == null) return;
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = true;

        var h = new Held { originalParent = ing.transform.parent, grab = grab, colliders = ing.GetComponentsInChildren<Collider>() };
        ing.transform.SetParent(transform, true);
        SetIgnore(h.colliders, true);   // ของในตะกร้าไม่ดันตัวตะกร้า (ไม่สั่นตอนถือ)
        if (grab != null)
        {
            grab.selectEntered.AddListener(OnItemGrabbed);
            grab.selectExited.AddListener(OnItemReleased);
        }
        held[ing] = h;
        TryCount(ing);
    }

    // ใส่ตะกร้า = เก็บเข้าภารกิจทันที (ขั้น "เก็บใบกะเพราและพริกจากสวน") ไม่ต้องรอถึงครัว
    // ยังไม่ได้รับภารกิจ/ยังไม่ถึงขั้นนี้: จำไว้ แล้วลองนับใหม่ทุกครึ่งวินาที
    private readonly HashSet<IngredientIdentity> pending = new();
    private float nextRetry;

    private void TryCount(IngredientIdentity ing)
    {
        if (ing == null || ing.CurrentState != IngredientState.Raw) { pending.Remove(ing); return; }
        var objective = FindAnyObjectByType<ObjectiveManager>();
        if (objective == null) return;
        IngredientCollectionResult result = objective.TryCollectIngredient(ing);
        bool firstTry = !pending.Contains(ing);
        if (result == IngredientCollectionResult.WrongObjective) pending.Add(ing);
        else pending.Remove(ing);
        if (firstTry || result == IngredientCollectionResult.Correct)
        {
            var feedback = FindAnyObjectByType<CollectionFeedbackUI>();
            if (feedback != null) feedback.ShowResult(result, ing);
        }
    }

    // หยิบของออกจากตะกร้า
    private void OnItemGrabbed(SelectEnterEventArgs args)
    {
        var ing = args.interactableObject.transform.GetComponent<IngredientIdentity>();
        if (ing == null || !held.TryGetValue(ing, out var h)) return;
        ing.transform.SetParent(h.originalParent, true);
    }

    // ปล่อยของที่หยิบออก: XRI คืนค่า kinematic/parent ตอนหยิบ (คือของในตะกร้า) จึงต้องคืนเป็นของปกติเอง
    private void OnItemReleased(SelectExitEventArgs args)
    {
        var ing = args.interactableObject.transform.GetComponent<IngredientIdentity>();
        if (ing == null || !held.TryGetValue(ing, out var h)) return;
        Release(ing, h);
        ing.transform.SetParent(h.originalParent, true);
        var rb = ing.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = false; rb.useGravity = true; }
    }

    private void Release(IngredientIdentity ing, Held h)
    {
        SetIgnore(h.colliders, false);
        if (h.grab != null)
        {
            h.grab.selectEntered.RemoveListener(OnItemGrabbed);
            h.grab.selectExited.RemoveListener(OnItemReleased);
        }
        held.Remove(ing);
    }

    private void FixedUpdate()
    {
        leaving.Clear();
        foreach (var kv in held)
        {
            var ing = kv.Key;
            bool grabbed = kv.Value.grab != null && kv.Value.grab.isSelected;
            // ถูกรีเซ็ตรอบ/ถูกย้ายไปที่อื่น (เช่น ตักลงกระทะ) → ไม่ใช่ของในตะกร้าแล้ว
            if (ing == null || (!grabbed && ing.transform.parent != transform)) { leaving.Add(ing); continue; }
            // ปลุก rigidbody ไว้ ให้จุดเก็บวัตถุดิบ (OnTriggerStay) เห็นของในตะกร้าแม้วางนิ่ง
            var rb = ing.GetComponent<Rigidbody>();
            if (rb != null) rb.WakeUp();
        }
        foreach (var ing in leaving)
            if (held.TryGetValue(ing, out var h)) Release(ing, h);

        if (pending.Count > 0 && Time.time >= nextRetry)
        {
            nextRetry = Time.time + 0.5f;
            foreach (var ing in new List<IngredientIdentity>(pending))
                if (ing != null && held.ContainsKey(ing)) TryCount(ing);
                else pending.Remove(ing);
        }
    }

    private void SetIgnore(Collider[] items, bool ignore)
    {
        foreach (var a in items)
        {
            if (a == null) continue;
            foreach (var b in basketColliders)
                if (b != null && !b.isTrigger) Physics.IgnoreCollision(a, b, ignore);
        }
    }

    // เริ่มรอบใหม่: ของในตะกร้ากลับที่เดิม (IngredientIdentity.ResetIngredient) ตะกร้ากลับตีนบันได
    public void ResetBasket()
    {
        foreach (var kv in new List<KeyValuePair<IngredientIdentity, Held>>(held))
            if (kv.Key != null) Release(kv.Key, kv.Value);
        held.Clear();
        pending.Clear();
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        transform.SetPositionAndRotation(startPos, startRot);
    }
}
