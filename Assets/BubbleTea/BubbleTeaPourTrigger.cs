
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaPourTrigger : UdonSharpBehaviour
{
    [Header("References")]
    public BubbleTeaBucket bucket;

    public override void Interact()
    {
        if (bucket == null)
        {
            Debug.Log("[BubbleTea] 找不到 TeaBucket");
            return;
        }

        bucket.TogglePouring();
    }
}
