using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class BubbleTeaCupPickupBridge : UdonSharpBehaviour
{
    [Header("References")]
    public BubbleTeaCup cupData;

    [Header("Drink Settings")]
    [Tooltip("每次連續飲用更新所消耗的液體量")]
    [Range(1, 100)]
    public int drinkAmountMl = 15;
    [Tooltip("連續飲用更新間隔（秒）")]
    public float drinkTickInterval = 0.2f;

    [Header("Shake Settings")]
    public bool enableShake = true;

    [Tooltip("速度超過這個值才算有效揮動（公尺/秒）。太難搖就調低")]
    public float shakeMinSpeed = 1.0f;

    [Tooltip("需要連續來回幾次方向反轉才算搖勻")]
    [Range(3, 20)]
    public int shakeReversalsRequired = 6;

    [Tooltip("兩次反轉之間的最短間隔（秒），用來濾掉抖動")]
    public float shakeMinInterval = 0.06f;

    [Tooltip("停止揮動超過這個時間，累積次數歸零（秒）")]
    public float shakeResetTime = 0.6f;

    private bool isHeld = false;
    private bool isDrinking = false;
    private float drinkElapsed;

    private Vector3 lastPos;
    private Vector3 smoothVel;
    private Vector3 lastDir;
    private bool hasDir = false;

    private int reversalCount = 0;
    private float lastReversalTime = -999f;

    public override void OnPickup()
    {
        isHeld = true;
        ResetShakeTracking();

        if (cupData == null || Networking.LocalPlayer == null)
            return;

        Networking.SetOwner(
            Networking.LocalPlayer,
            cupData.gameObject
        );

        cupData.OnRootPickup();

        Debug.Log("[BubbleTea] 杯子 Ownership 已取得");
    }

    public override void OnDrop()
    {
        isHeld = false;
        isDrinking = false;
        reversalCount = 0;
    }

    public override void OnPickupUseDown()
    {
        if (cupData == null)
        {
            Debug.Log("[BubbleTea] 找不到 CupData");
            return;
        }

        isDrinking = true;
        drinkElapsed = 0f;
        DrinkOnce();
    }

    public override void OnPickupUseUp()
    {
        isDrinking = false;
    }

    private void ResetShakeTracking()
    {
        lastPos = transform.position;
        smoothVel = Vector3.zero;
        lastDir = Vector3.zero;
        hasDir = false;
        reversalCount = 0;
        lastReversalTime = -999f;
    }

    // 偵測「拿著杯子來回揮動」：
    // 速度夠快時記錄移動方向，方向和上一次有效方向相反就算一次反轉。
    private void Update()
    {
        if (!isHeld || cupData == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f)
            return;

        if (isDrinking)
        {
            drinkElapsed += dt;
            float interval = Mathf.Max(0.05f, drinkTickInterval);
            if (drinkElapsed >= interval)
            {
                int ticks = Mathf.FloorToInt(drinkElapsed / interval);
                drinkElapsed -= ticks * interval;

                int consumed = cupData.DrinkLiquid(drinkAmountMl * ticks);
                if (consumed <= 0 && cupData.GetTotalLiquidMl() <= 0)
                    isDrinking = false;
            }
        }

        if (!enableShake)
            return;

        Vector3 pos = transform.position;
        Vector3 vel = (pos - lastPos) / dt;
        lastPos = pos;

        // 稍微平滑，避免單格抖動被誤判
        smoothVel = Vector3.Lerp(smoothVel, vel, 0.4f);

        // 停手太久就歸零
        if (reversalCount > 0 &&
            Time.time - lastReversalTime > shakeResetTime)
        {
            reversalCount = 0;
        }

        float speed = smoothVel.magnitude;

        if (speed < shakeMinSpeed)
            return;

        Vector3 dir = smoothVel / speed;

        if (hasDir &&
            Vector3.Dot(dir, lastDir) < 0f &&
            Time.time - lastReversalTime >= shakeMinInterval)
        {
            reversalCount++;
            lastReversalTime = Time.time;

            if (reversalCount >= shakeReversalsRequired)
            {
                reversalCount = 0;
                TryMarkShaken();
            }
        }

        lastDir = dir;
        hasDir = true;
    }

    private void DrinkOnce()
    {
        int consumed = cupData.DrinkLiquid(drinkAmountMl);
        if (consumed > 0)
        {
            Debug.Log("[BubbleTea] 持續飲用中 | 本次：" + consumed + " ml");
        }
        else
        {
            Debug.Log("[BubbleTea] 無法飲用");
            if (cupData.GetTotalLiquidMl() <= 0)
                isDrinking = false;
        }
    }

    private void TryMarkShaken()
    {
        if (cupData.IsShaken())
            return;

        if (cupData.GetTotalLiquidMl() <= 0)
        {
            Debug.Log("[BubbleTea] 杯子是空的，不需要搖");
            return;
        }

        if (cupData.MarkShaken())
            Debug.Log("[BubbleTea] 搖勻完成");
        else
            Debug.Log("[BubbleTea] 無法搖勻（杯子可能已封口）");
    }
}