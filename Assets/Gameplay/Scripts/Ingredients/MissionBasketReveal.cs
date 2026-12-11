using System.Collections;
using UnityEngine;

// ตะกร้าเก็บผัก: ซ่อนไว้จนกว่าผู้เล่นจะรับภารกิจจากป้าแสง แล้วค่อยโผล่ข้างตัวป้า (ขยายขึ้นเบา ๆ)
// เริ่มรอบใหม่ (ยังไม่รับภารกิจ) ตะกร้าหายไปอีกครั้ง
// ใส่สคริปต์นี้ที่วัตถุที่เปิดอยู่ตลอด (HarvestBasketSpot) ไม่ใช่ที่ตัวตะกร้า
public class MissionBasketReveal : MonoBehaviour
{
    [SerializeField] private ObjectiveManager objectiveManager;
    [SerializeField] private GameObject basket;
    [SerializeField] private float popSeconds = 0.35f;

    private Vector3 fullScale = Vector3.one;

    private void Awake()
    {
        if (objectiveManager == null) objectiveManager = FindFirstObjectByType<ObjectiveManager>();
        if (basket != null) fullScale = basket.transform.localScale;
    }

    private void OnEnable()
    {
        if (objectiveManager != null) objectiveManager.ObjectiveChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (objectiveManager != null) objectiveManager.ObjectiveChanged -= Refresh;
    }

    private void Refresh()
    {
        if (basket == null) return;
        bool show = objectiveManager == null || objectiveManager.MissionAccepted;
        if (basket.activeSelf == show) return;
        basket.SetActive(show);
        if (show && isActiveAndEnabled) StartCoroutine(Pop());
    }

    private IEnumerator Pop()
    {
        for (float t = 0f; t < popSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0.2f, 1f, t / popSeconds);
            basket.transform.localScale = fullScale * k;
            yield return null;
        }
        basket.transform.localScale = fullScale;
    }
}
