using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using VRC.SDK3.Components;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class GiftLotteryBox : UdonSharpBehaviour
{
    [Header("外部文字檔 (.txt)")]
    public TextAsset giftListFile;

    [Header("物件池與位置設定")]
    public VRCObjectPool stickPool;
    public Transform spawnOrigin;
    public Transform floatTarget;

    private string[] _names;
    private string[] _urls;
    private string[] _messages;
    private int _totalCount;

    [UdonSynced] private bool[] _drawnFlags;
    [UdonSynced] private int _lastDrawnIndex = -1;

    void Start()
    {
        ParseTextFile();
        Debug.Log($"[診斷 1] 初始化完成，共讀取到 {_totalCount} 支籤");

        if (Networking.IsOwner(gameObject))
        {
            _drawnFlags = new bool[_totalCount];
            RequestSerialization();
        }
    }

    private void ParseTextFile()
    {
        if (giftListFile == null)
        {
            Debug.LogError("[錯誤] giftListFile 是空的！請在 Inspector 放入 txt 檔");
            _totalCount = 1;
            _names = new string[] { "測試姓名" };
            _urls = new string[] { "https://example.com" };
            _messages = new string[] { "測試內容" };
            return;
        }

        string[] lines = giftListFile.text.Split(new string[] { "\r\n", "\n" }, System.StringSplitOptions.RemoveEmptyEntries);
        _totalCount = lines.Length;
        _names = new string[_totalCount];
        _urls = new string[_totalCount];
        _messages = new string[_totalCount];

        for (int i = 0; i < _totalCount; i++)
        {
            string[] parts = lines[i].Split('|');
            _names[i] = parts.Length > 0 ? parts[0].Trim() : "匿名";
            _urls[i] = parts.Length > 1 ? parts[1].Trim() : "";
            _messages[i] = parts.Length > 2 ? parts[2].Trim() : "";
        }
    }

    public override void Interact()
    {
        Debug.Log("[診斷 2] 玩家成功點擊了籤筒 (Interact 觸發)");

        if (!Networking.IsOwner(gameObject))
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
        }

        if (stickPool != null && !Networking.IsOwner(stickPool.gameObject))
        {
            Networking.SetOwner(Networking.LocalPlayer, stickPool.gameObject);
        }

        DrawRandomStick();
    }

    private void DrawRandomStick()
    {
        if (_drawnFlags == null || _drawnFlags.Length != _totalCount)
        {
            _drawnFlags = new bool[_totalCount];
        }

        int availableCount = 0;
        for (int i = 0; i < _totalCount; i++)
        {
            if (!_drawnFlags[i]) availableCount++;
        }

        Debug.Log($"[診斷 3] 剩餘可抽籤數：{availableCount}");

        if (availableCount == 0)
        {
            Debug.LogWarning("[提示] 所有籤都已經抽完了！");
            return;
        }

        int randomPick = Random.Range(0, availableCount);
        int selectedIndex = -1;
        int currentStep = 0;

        for (int i = 0; i < _totalCount; i++)
        {
            if (!_drawnFlags[i])
            {
                if (currentStep == randomPick)
                {
                    selectedIndex = i;
                    break;
                }
                currentStep++;
            }
        }

        if (selectedIndex != -1)
        {
            _drawnFlags[selectedIndex] = true;
            _lastDrawnIndex = selectedIndex;
            RequestSerialization();

            Debug.Log($"[診斷 4] 抽中第 {selectedIndex} 號籤 ({_names[selectedIndex]})，準備從物件池生成");
            SpawnStickFromPool(selectedIndex);
        }
    }

    public override void OnDeserialization()
    {
        if (_lastDrawnIndex >= 0 && _lastDrawnIndex < _totalCount)
        {
            UpdateActiveStickData(_lastDrawnIndex);
        }
    }

    private void SpawnStickFromPool(int index)
    {
        if (stickPool == null)
        {
            Debug.LogError("[錯誤] stickPool 欄位為空 (None)！");
            return;
        }

        GameObject stickObj = stickPool.TryToSpawn();
        if (stickObj != null)
        {
            Debug.Log($"[診斷 5] 成功從物件池取出物件：{stickObj.name}，目前座標：{stickObj.transform.position}");
            ApplyDataToStick(stickObj, index);
        }
        else
        {
            Debug.LogError("[錯誤] TryToSpawn() 回傳 null！請檢查 StickPool 裡的物件是否一開始就勾選啟用了，或是 Pool 陣列裡有空位 (None)！");
        }
    }

    private void UpdateActiveStickData(int index)
    {
        if (stickPool == null || stickPool.Pool == null) return;

        for (int i = stickPool.Pool.Length - 1; i >= 0; i--)
        {
            GameObject obj = stickPool.Pool[i];
            if (obj != null && obj.activeSelf)
            {
                LotteryStickItem item = obj.GetComponent<LotteryStickItem>();
                if (item != null && !item.IsConfigured)
                {
                    ApplyDataToStick(obj, index);
                    break;
                }
            }
        }
    }

    private void ApplyDataToStick(GameObject stickObj, int index)
    {
        LotteryStickItem stickScript = stickObj.GetComponent<LotteryStickItem>();
        if (stickScript != null)
        {
            Vector3 start = spawnOrigin != null ? spawnOrigin.position : transform.position;
            Vector3 target = floatTarget != null ? floatTarget.position : transform.position + Vector3.up;
            
            Debug.Log($"[診斷 6] 設定籤座標：起點 {start} -> 終點 {target}");
            stickScript.SetupStick(_names[index], _messages[index], _urls[index], start, target);
        }
        else
        {
            Debug.LogError($"[錯誤] 物件 {stickObj.name} 身上找不到 LotteryStickItem 腳本！");
        }
    }
}