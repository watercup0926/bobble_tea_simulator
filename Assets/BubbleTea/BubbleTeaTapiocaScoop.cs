using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class BubbleTeaTapiocaScoop : UdonSharpBehaviour
{
    [Header("References")]
    public BubbleTeaTapiocaContainer tapiocaContainer;

    [Header("Scoop Settings")]
    [Range(1, 20)]
    public int pearlsPerScoop = 5;

    [Range(1, 50)]
    public int maxCarryPearls = 5;

    [Tooltip("碰到偵測區後，狀態保留多久（秒）。避免碰撞體進出造成瞬間判斷失敗")]
    public float detectHoldTime = 0.25f;

    [Header("Synced State")]
    [UdonSynced] private int syncedCarriedPearls;

    private float lastContainerSeenTime = -999f;
    private float lastCupSeenTime = -999f;
    private BubbleTeaCup lastCup;

    public int GetCarriedPearls()
    {
        return syncedCarriedPearls;
    }

    public override void OnPickup()
    {
        TakeOwnership();
        Debug.Log("[TapiocaScoop] 已拿起勺子");
    }

    public override void OnPickupUseDown()
    {
        if (!TakeOwnership())
            return;

        bool inContainer = IsInContainer();
        BubbleTeaCup cup = GetNearbyCup();

        // 診斷用：看這一行就知道按下 Use 時勺子認為自己在哪
        Debug.Log("[TapiocaScoop] Use | 勺內=" + syncedCarriedPearls +
            " | 在容器內=" + inContainer +
            " | 在杯子內=" + (cup != null));

        // 1. 手上有珍珠，而且在杯子範圍 → 倒入（優先）
        if (syncedCarriedPearls > 0 && cup != null)
        {
            PourPearlsIntoCup(cup);
            return;
        }

        // 2. 在容器範圍 → 舀取
        if (inContainer)
        {
            ScoopPearls();
            return;
        }

        // 3. 在杯子範圍但勺子是空的
        if (cup != null)
        {
            Debug.Log("[TapiocaScoop] 勺子裡沒有珍珠，請先到容器舀取");
            return;
        }

        Debug.Log("[TapiocaScoop] 請將勺尖放入珍珠容器，或移到杯口內");
    }

    private bool IsInContainer()
    {
        return Time.time - lastContainerSeenTime <= detectHoldTime;
    }

    private BubbleTeaCup GetNearbyCup()
    {
        if (lastCup == null)
            return null;

        if (Time.time - lastCupSeenTime > detectHoldTime)
            return null;

        return lastCup;
    }

    private void ScoopPearls()
    {
        if (tapiocaContainer == null)
        {
            Debug.LogError("[TapiocaScoop] 未指定 Tapioca Container");
            return;
        }

        int room = maxCarryPearls - syncedCarriedPearls;

        if (room <= 0)
        {
            Debug.Log("[TapiocaScoop] 勺子已滿（" + syncedCarriedPearls +
                "/" + maxCarryPearls + "），請先倒入杯子");
            return;
        }

        int request = Mathf.Min(pearlsPerScoop, room);
        int taken = tapiocaContainer.TakePearls(request);

        if (taken <= 0)
        {
            Debug.Log("[TapiocaScoop] 沒有舀到珍珠，請確認容器庫存及 Ownership");
            return;
        }

        syncedCarriedPearls += taken;
        RequestSerialization();

        Debug.Log("[TapiocaScoop] 舀取成功 | 勺內：" +
            syncedCarriedPearls + "/" + maxCarryPearls + " 顆");
    }

    private void PourPearlsIntoCup(BubbleTeaCup cup)
    {
        if (cup.IsSealed())
        {
            Debug.Log("[TapiocaScoop] 杯子已封口，不能加入珍珠");
            return;
        }

        int accepted = cup.AddTapioca(syncedCarriedPearls);

        if (accepted <= 0)
        {
            Debug.Log("[TapiocaScoop] 杯子無法加入珍珠 | 杯內=" +
                cup.GetTapiocaCount() + "/" + cup.maxTapiocaCount);
            return;
        }

        syncedCarriedPearls -= accepted;
        RequestSerialization();

        Debug.Log("[TapiocaScoop] 倒入成功 | 倒入：" + accepted +
            " 顆 | 勺內剩餘：" + syncedCarriedPearls +
            " 顆 | 杯內：" + cup.GetTapiocaCount() +
            "/" + cup.maxTapiocaCount);
    }

    // 記錄「最近一次碰到」的時間，不依賴 Exit 事件
    private void RegisterOverlap(Collider other)
    {
        BubbleTeaTapiocaContainer source =
            other.GetComponentInParent<BubbleTeaTapiocaContainer>();

        if (source != null)
        {
            if (tapiocaContainer == null || source == tapiocaContainer)
                lastContainerSeenTime = Time.time;

            return;
        }

        BubbleTeaCupPickupBridge bridge =
            other.GetComponentInParent<BubbleTeaCupPickupBridge>();

        if (bridge != null && bridge.cupData != null)
        {
            lastCup = bridge.cupData;
            lastCupSeenTime = Time.time;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        RegisterOverlap(other);
    }

    private void OnTriggerStay(Collider other)
    {
        RegisterOverlap(other);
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
        Debug.Log("[TapiocaScoop] 勺內珍珠數量同步：" + syncedCarriedPearls);
    }
}