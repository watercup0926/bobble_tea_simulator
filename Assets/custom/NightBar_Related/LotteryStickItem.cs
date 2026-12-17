using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using TMPro;

[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class LotteryStickItem : UdonSharpBehaviour
{
    [Header("籤身 3D 文字 (TextMeshPro - Text)")]
    public TextMeshPro nameText;
    public TextMeshPro messageText;

    [Header("籤身內建網址輸入框 (需在 Canvas 下)")]
    public TMP_InputField urlInputField;

    [Header("漂浮動畫設定")]
    public float flySpeed = 3.0f;
    public float hoverAmplitude = 0.02f;
    public float hoverFrequency = 2.0f;

    [HideInInspector] public bool IsConfigured = false;

    private Vector3 _startPos;
    private Vector3 _targetPos;
    private bool _needResetPos = false;
    private bool _isFloating = false;
    private float _timer = 0f;
    private string _assignedUrl;
    private VRC_Pickup _pickup;

    void Start()
    {
        _pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        if (urlInputField != null)
        {
            urlInputField.readOnly = true;
        }
    }

    public void SetupStick(string senderName, string message, string rawUrl, Vector3 startPos, Vector3 targetPos)
    {
        if (nameText != null) nameText.text = senderName;
        if (messageText != null) messageText.text = message;

        _assignedUrl = rawUrl;
        if (urlInputField != null)
        {
            urlInputField.text = _assignedUrl;
            urlInputField.gameObject.SetActive(false);
        }

        _startPos = startPos;
        _targetPos = targetPos;
        _needResetPos = true;
        _timer = 0f;
        _isFloating = true;
        IsConfigured = true;
    }

    void Update()
    {
        if (_needResetPos)
        {
            transform.position = _startPos;
            _needResetPos = false;
            return;
        }

        if (!_isFloating) return;
        if (_pickup != null && _pickup.IsHeld)
        {
            _isFloating = false;
            return;
        }

        _timer += Time.deltaTime;
        Vector3 currentBasePos = Vector3.Lerp(transform.position, _targetPos, Time.deltaTime * flySpeed);
        float hoverOffset = Mathf.Sin(_timer * hoverFrequency) * hoverAmplitude;
        transform.position = new Vector3(currentBasePos.x, currentBasePos.y + hoverOffset * Time.deltaTime * 10f, currentBasePos.z);

        if (Networking.LocalPlayer != null)
        {
            Vector3 playerHeadPos = Networking.LocalPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            Vector3 lookDir = transform.position - playerHeadPos;
            lookDir.y = 0;
            if (lookDir != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }
    }

    public override void OnPickup()
    {
        _isFloating = false;
        if (!Networking.IsOwner(gameObject))
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
        }
    }

    public override void OnPickupUseDown()
    {
        if (urlInputField == null) return;

        bool nextState = !urlInputField.gameObject.activeSelf;
        urlInputField.gameObject.SetActive(nextState);

        if (nextState)
        {
            urlInputField.text = _assignedUrl;
        }
    }

    void OnDisable()
    {
        _isFloating = false;
        _needResetPos = false;
        IsConfigured = false;
        if (urlInputField != null)
        {
            urlInputField.gameObject.SetActive(false);
        }
    }
}