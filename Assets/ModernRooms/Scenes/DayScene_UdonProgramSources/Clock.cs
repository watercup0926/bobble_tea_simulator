using UdonSharp;
using UnityEngine;

public class Clock : UdonSharpBehaviour
{
    // 長針（分針）と短針（時針）のTransformをインスペクタで設定
    public Transform minuteHand;  // 長針（分針）
    public Transform hourHand;    // 短針（時針）

    private void Start()
    {
        // 初期設定（針を正しい位置に合わせる）
        UpdateClock();
    }

    private void Update()
    {
        // 毎フレーム時計を更新
        UpdateClock();
    }

    // 時計を更新するメソッド
    private void UpdateClock()
    {
        // 現在の時間を取得
        System.DateTime currentTime = System.DateTime.Now;

        // 分針（長針）の回転角度を計算 (1分で6度回転)
        float minuteAngle = currentTime.Minute * 6;
        // 分針を現在の角度に回転させる
        minuteHand.localRotation = Quaternion.Euler(0, 0, -minuteAngle);

        // 時針（短針）の回転角度を計算 (1時間で30度回転 + 分による微調整)
        float hourAngle = (currentTime.Hour % 12) * 30 + (currentTime.Minute / 2f);  // 時針は分も影響する
        // 時針を現在の角度に回転させる
        hourHand.localRotation = Quaternion.Euler(0, 0, -hourAngle);
    }
}
