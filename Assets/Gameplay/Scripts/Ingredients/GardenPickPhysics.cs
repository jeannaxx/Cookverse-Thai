using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// ผักที่เด็ดจากสวน (พริก/กะเพรา): ห้อยนิ่งบนต้นจนกว่าจะหยิบ · พอเด็ดแล้วปล่อยมือ → ตกตามแรงโน้มถ่วง (ปล่อยเหนือตะกร้าก็ตกลงตะกร้า)
// ตกลงในตะกร้าแล้ว IngredientBasket จะตรึงไว้ในตะกร้าเอง
// เริ่มรอบใหม่: IngredientIdentity.ResetIngredient คืนค่าเดิม (ห้อยนิ่งบนต้น)
[RequireComponent(typeof(XRGrabInteractable))]
public class GardenPickPhysics : MonoBehaviour
{
    private XRGrabInteractable grab;
    private Rigidbody body;

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
    }

    private void OnEnable() => grab.selectExited.AddListener(OnReleased);
    private void OnDisable() => grab.selectExited.RemoveListener(OnReleased);

    private void OnReleased(SelectExitEventArgs args)
    {
        if (body == null || grab.isSelected) return;          // ส่งต่ออีกมือ: ยังถืออยู่
        if (TryGetComponent(out GardenPickPull pull) && !pull.Detached) return;   // ยังไม่หลุดจากต้น: GardenPickPull พากลับที่เดิม
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // ชิ้นเล็ก ไม่ให้ตกทะลุพื้น
        body.WakeUp();
    }
}
