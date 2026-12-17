using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class BubbleTeaTapiocaContainer : UdonSharpBehaviour
{
    [Header("Stock")]
    [UdonSynced] public int syncedStock = 500;

    public int GetStock()
    {
        return syncedStock;
    }

    public int TakePearls(int requestedAmount)
    {
        if (requestedAmount <= 0 || syncedStock <= 0)
            return 0;

        if (!TakeOwnership())
            return 0;

        int taken = Mathf.Min(requestedAmount, syncedStock);
        syncedStock -= taken;

        RequestSerialization();

        Debug.Log("[TapiocaContainer] 舀取珍珠：" + taken +
            " 顆 | 剩餘庫存：" + syncedStock);

        return taken;
    }

    private bool TakeOwnership()
    {
        if (Networking.LocalPlayer == null)
            return false;

        if (!Networking.IsOwner(gameObject))
            Networking.SetOwner(Networking.LocalPlayer, gameObject);

        return Networking.IsOwner(gameObject);
    }

    public override void OnDeserialization()
    {
        Debug.Log("[TapiocaContainer] 庫存同步：" + syncedStock);
    }
}
