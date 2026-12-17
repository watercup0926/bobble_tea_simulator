using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaSealingStation : UdonSharpBehaviour
{
    [Header("Seal Zone")]
    [Tooltip("掛載此腳本的 Sphere Collider，需勾選 Is Trigger")]
    public SphereCollider sealingSphere;

    private void Start()
    {
        if (sealingSphere == null)
            sealingSphere = GetComponent<SphereCollider>();

        if (sealingSphere == null)
            Debug.LogError("[BubbleTeaSealingStation] 請指定封膜區的 Sphere Collider");
        else if (sealingSphere.gameObject != gameObject)
            Debug.LogError("[BubbleTeaSealingStation] 腳本必須掛在指定的 Sphere Collider 所在物件上");
        else if (!sealingSphere.isTrigger)
            Debug.LogError("[BubbleTeaSealingStation] 封膜區 Sphere Collider 必須勾選 Is Trigger");
    }

    private void OnTriggerEnter(Collider other)
    {
        TrySealCup(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TrySealCup(other);
    }

    private void TrySealCup(Collider other)
    {
        if (sealingSphere == null || sealingSphere.gameObject != gameObject ||
            !sealingSphere.enabled || !sealingSphere.isTrigger)
            return;

        BubbleTeaCupPickupBridge bridge =
            other.GetComponentInParent<BubbleTeaCupPickupBridge>();

        if (bridge == null || bridge.cupData == null)
            return;

        if (bridge.cupData.SealCup())
            Debug.Log("[BubbleTeaSealingStation] 杯子已封膜並插入吸管");
    }
}
