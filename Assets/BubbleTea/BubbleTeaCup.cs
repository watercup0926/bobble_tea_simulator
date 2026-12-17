using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class BubbleTeaCup : UdonSharpBehaviour
{
    [Header("Cup Settings")]
    public int capacityMl = 500;

    [Header("Tapioca Settings")]
    [Range(1, 150)]
    public int maxTapiocaCount = 20;

    [Header("Pour Detection")]
    public BoxCollider cupPourZone;

    [Header("Visual")]
    public BubbleTeaLiquidVisual liquidMeshVisual;
    public BubbleTeaTapiocaMesh tapiocaMeshVisual;
    public GameObject sealFilm;
    public GameObject strawObject;

    [Header("Synced Data")]
    [UdonSynced] private int syncedTeaMl;
    [UdonSynced] private int syncedMilkMl;
    [UdonSynced] private bool syncedShaken;
    [UdonSynced] private bool syncedSealed;
    [UdonSynced] private int syncedTapiocaCount;

    private void Start()
    {
        RefreshVisual();
    }

    public int GetTeaMl() { return syncedTeaMl; }
    public int GetMilkMl() { return syncedMilkMl; }
    public int GetTotalLiquidMl() { return syncedTeaMl + syncedMilkMl; }
    public int GetTapiocaCount() { return syncedTapiocaCount; }
    public bool IsShaken() { return syncedShaken; }
    public bool IsSealed() { return syncedSealed; }

    public bool CanReceiveLiquid()
    {
        return !syncedSealed && GetTotalLiquidMl() < capacityMl;
    }

    public bool CanReceiveTapioca()
    {
        return !syncedSealed && syncedTapiocaCount < maxTapiocaCount;
    }

    public int AddLiquid(int ingredientType, int amountMl)
    {
        if (amountMl <= 0) return 0;
        if (ingredientType != 0 && ingredientType != 1) return 0;
        if (!CanReceiveLiquid() || !TakeOwnership()) return 0;

        int remaining = capacityMl - GetTotalLiquidMl();
        int accepted = Mathf.Min(amountMl, remaining);
        if (accepted <= 0) return 0;

        if (ingredientType == 0) syncedTeaMl += accepted;
        else syncedMilkMl += accepted;

        RequestSerialization();
        RefreshVisual();

        Debug.Log("[BubbleTeaCup] 倒入成功 | 茶：" + syncedTeaMl +
            " ml | 牛奶：" + syncedMilkMl + " ml | 總量：" +
            GetTotalLiquidMl() + "/" + capacityMl + " ml");

        return accepted;
    }

    // 珍珠數量不佔用液體容量。
    public int AddTapioca(int amount)
    {
        if (amount <= 0) return 0;
        if (!CanReceiveTapioca() || !TakeOwnership()) return 0;

        int room = maxTapiocaCount - syncedTapiocaCount;
        int accepted = Mathf.Min(amount, room);
        if (accepted <= 0) return 0;

        syncedTapiocaCount += accepted;
        RequestSerialization();
        RefreshVisual();

        Debug.Log("[BubbleTeaCup] 珍珠加入成功 | 本次：" + accepted +
            " 顆 | 杯內總數：" + syncedTapiocaCount);

        return accepted;
    }

    public int DrinkLiquid(int amountMl)
    {
        if (amountMl <= 0) return 0;

        int total = GetTotalLiquidMl();
        if (total <= 0)
        {
            Debug.Log("[BubbleTeaCup] 杯子已經喝完");
            return 0;
        }

        if (!TakeOwnership()) return 0;

        int consumed = Mathf.Min(amountMl, total);
        int previousTapiocaCount = syncedTapiocaCount;
        int remainingLiquid = total - consumed;
        int teaRemoved = Mathf.RoundToInt(consumed * (float)syncedTeaMl / total);
        teaRemoved = Mathf.Clamp(teaRemoved, 0, syncedTeaMl);

        int milkRemoved = consumed - teaRemoved;
        if (milkRemoved > syncedMilkMl)
        {
            milkRemoved = syncedMilkMl;
            teaRemoved = consumed - milkRemoved;
        }

        syncedTeaMl -= teaRemoved;
        syncedMilkMl -= milkRemoved;
        syncedTapiocaCount = remainingLiquid <= 0
            ? 0
            : Mathf.CeilToInt(previousTapiocaCount * (float)remainingLiquid / total);

        RequestSerialization();
        RefreshVisual();

        Debug.Log("[BubbleTeaCup] 喝飲料成功 | 喝掉：" + consumed +
            " ml | 剩餘茶：" + syncedTeaMl + " ml | 剩餘牛奶：" +
            syncedMilkMl + " ml | 剩餘總量：" + GetTotalLiquidMl() +
            " ml | 剩餘珍珠：" + syncedTapiocaCount + " 顆");

        if (GetTotalLiquidMl() <= 0)
            Debug.Log("[BubbleTeaCup] 飲料已喝完");

        return consumed;
    }

    public bool SealCup()
    {
        if (syncedSealed || GetTotalLiquidMl() <= 0 || !TakeOwnership())
            return false;

        syncedSealed = true;
        RequestSerialization();
        RefreshVisual();
        return true;
    }

    public bool MarkShaken()
    {
        if (syncedSealed || !TakeOwnership())
            return false;

        syncedShaken = true;
        RequestSerialization();
        RefreshVisual();
        return true;
    }

    public void OnRootPickup()
    {
        TakeOwnership();
    }

    private bool TakeOwnership()
    {
        if (Networking.LocalPlayer == null) return false;

        if (!Networking.IsOwner(gameObject))
            Networking.SetOwner(Networking.LocalPlayer, gameObject);

        return Networking.IsOwner(gameObject);
    }

    public override void OnDeserialization()
    {
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        if (liquidMeshVisual != null)
        {
            liquidMeshVisual.SetFill(GetTotalLiquidMl(), capacityMl);
            liquidMeshVisual.SetMixState(syncedTeaMl, syncedMilkMl, syncedShaken);
        }

        if (tapiocaMeshVisual != null)
            tapiocaMeshVisual.SetPearlCount(syncedTapiocaCount);

        if (sealFilm != null)
        {
            if (syncedSealed)
                LockSealFilmToCup();

            sealFilm.SetActive(syncedSealed);
        }

        if (strawObject != null)
            strawObject.SetActive(syncedSealed);
    }

    private void LockSealFilmToCup()
    {
        Transform cupRoot = transform.parent != null ? transform.parent : transform;
        if (sealFilm.transform.parent != cupRoot)
            sealFilm.transform.SetParent(cupRoot, true);

        Rigidbody body = (Rigidbody)sealFilm.GetComponent(typeof(Rigidbody));
        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.useGravity = false;
            body.isKinematic = true;
        }

        VRC.SDK3.Components.VRCPickup pickup =
            (VRC.SDK3.Components.VRCPickup)sealFilm.GetComponent(
                typeof(VRC.SDK3.Components.VRCPickup));
        if (pickup != null)
            pickup.enabled = false;

        VRC.SDK3.Components.VRCObjectSync objectSync =
            (VRC.SDK3.Components.VRCObjectSync)sealFilm.GetComponent(
                typeof(VRC.SDK3.Components.VRCObjectSync));
        if (objectSync != null)
            objectSync.enabled = false;
    }
}
