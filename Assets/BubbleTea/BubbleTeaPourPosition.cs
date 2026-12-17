
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaPourPosition : UdonSharpBehaviour
{
    [Header("References")]
    public BubbleTeaBucket bucket;
    public Transform pourPoint;

    [Header("Debug")]
    public bool debugEnabled = true;

    private float nextDebugTime;

    private void OnTriggerStay(Collider other)
    {
        if (bucket == null || pourPoint == null)
            return;

        BubbleTeaCupPickupBridge bridge =
            other.GetComponentInParent<BubbleTeaCupPickupBridge>();

        if (bridge == null)
            return;

        if (bridge.cupData == null)
            return;

        BubbleTeaCup cup = bridge.cupData;

        if (cup.cupPourZone == null)
        {
            DebugLog("[DEBUG] CupPourZone 未設定");
            return;
        }

        if (!IsPourPointInside(cup))
            return;

        DebugLog("[DEBUG] 出茶點位於杯內");

        bucket.TryPour(cup);
    }

    public bool IsPourPointInside(BubbleTeaCup cup)
    {
        if (cup == null) return false;
        if (pourPoint == null) return false;
        if (cup.cupPourZone == null) return false;

        BoxCollider zone = cup.cupPourZone;

        Vector3 localPoint =
            zone.transform.InverseTransformPoint(
                pourPoint.position
            );

        Vector3 center = zone.center;
        Vector3 halfSize = zone.size * 0.5f;

        return
            localPoint.x >= center.x - halfSize.x &&
            localPoint.x <= center.x + halfSize.x &&
            localPoint.y >= center.y - halfSize.y &&
            localPoint.y <= center.y + halfSize.y &&
            localPoint.z >= center.z - halfSize.z &&
            localPoint.z <= center.z + halfSize.z;
    }

    private void DebugLog(string message)
    {
        if (!debugEnabled) return;
        if (Time.time < nextDebugTime) return;

        Debug.Log(message);

        nextDebugTime = Time.time + 1f;
    }
}
