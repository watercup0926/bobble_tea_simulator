
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class BubbleTeaBucket : UdonSharpBehaviour
{
    [Header("References")]
    public BubbleTeaPourPosition pourPosition;

    [Header("Ingredient")]
    [Tooltip("0 = Tea, 1 = Milk")]
    public int ingredientType = 0;

    [Header("Bucket Settings")]
    public int initialAmountMl = 2000;
    public int pourAmountMl = 10;
    public float pourInterval = 0.2f;

    [Header("Debug")]
    public bool debugEnabled = true;

    [UdonSynced] private int syncedRemainingMl;
    [UdonSynced] private bool syncedInitialized;

    [System.NonSerialized]
    public bool isPouring;

    private float nextPourTime;
    private float nextDebugTime;

    private void Start()
    {
        if (Networking.IsOwner(gameObject) &&
            !syncedInitialized)
        {
            InitializeBucket();
        }
    }

    private void InitializeBucket()
    {
        if (syncedInitialized) return;

        syncedRemainingMl = initialAmountMl;
        syncedInitialized = true;

        RequestSerialization();

        Debug.Log(
            "[BubbleTeaBucket] 初始化完成：" +
            syncedRemainingMl + " ml"
        );
    }

    public override void OnDeserialization()
    {
        Debug.Log(
            "[BubbleTeaBucket] 桶內液量同步：" +
            syncedRemainingMl + " ml"
        );
    }

    public override void OnOwnershipTransferred(VRCPlayerApi player)
    {
        if (Networking.IsOwner(gameObject) &&
            !syncedInitialized)
        {
            InitializeBucket();
        }
    }

    public void TogglePouring()
    {
        isPouring = !isPouring;

        if (isPouring)
        {
            Debug.Log("[BubbleTea] 倒茶開啟");
        }
        else
        {
            Debug.Log("[BubbleTea] 倒茶停止");
        }
    }

    public void TryPour(BubbleTeaCup cup)
    {
        if (!isPouring) return;

        if (cup == null) return;

        if (pourPosition == null)
        {
            DebugLog("[DEBUG] PourPosition 未設定");
            return;
        }

        if (!pourPosition.IsPourPointInside(cup))
        {
            return;
        }

        if (!cup.CanReceiveLiquid())
        {
            DebugLog("[DEBUG] 杯子已滿或已封口");
            return;
        }

        if (Time.time < nextPourTime) return;

        if (Networking.LocalPlayer == null) return;

        if (!Networking.IsOwner(gameObject))
        {
            Networking.SetOwner(
                Networking.LocalPlayer,
                gameObject
            );
        }

        if (!Networking.IsOwner(gameObject))
        {
            DebugLog("[DEBUG] 茶桶 Ownership 尚未取得");
            return;
        }

        if (!syncedInitialized)
        {
            InitializeBucket();
            return;
        }

        if (syncedRemainingMl <= 0)
        {
            DebugLog("[DEBUG] 茶桶已空");
            isPouring = false;
            return;
        }

        int cupRemaining =
            cup.capacityMl - cup.GetTotalLiquidMl();

        int amount = Mathf.Min(
            pourAmountMl,
            syncedRemainingMl
        );

        amount = Mathf.Min(amount, cupRemaining);

        if (amount <= 0) return;

        int accepted = cup.AddLiquid(
            ingredientType,
            amount
        );

        if (accepted <= 0)
        {
            DebugLog("[DEBUG] 杯子未接受液體");
            return;
        }

        syncedRemainingMl -= accepted;

        RequestSerialization();

        nextPourTime = Time.time + pourInterval;

        Debug.Log(
            "[BubbleTeaBucket] 倒液成功：" +
            accepted + " ml | 剩餘：" +
            syncedRemainingMl + " ml"
        );

        if (syncedRemainingMl <= 0)
        {
            isPouring = false;
            Debug.Log("[BubbleTeaBucket] 茶桶已空，停止倒茶");
        }
    }

    private void DebugLog(string message)
    {
        if (!debugEnabled) return;

        if (Time.time < nextDebugTime) return;

        Debug.Log(message);

        nextDebugTime = Time.time + 1f;
    }

    public int GetRemainingMl()
    {
        return syncedRemainingMl;
    }
}
