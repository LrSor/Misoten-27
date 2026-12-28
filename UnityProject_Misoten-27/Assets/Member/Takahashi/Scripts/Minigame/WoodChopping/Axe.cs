using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;

public class Axe : MiniGameObject
{
    //============================================================
    // JoyCon関連
    //============================================================
    private static readonly Joycon.Button[] m_buttons =
        Enum.GetValues(typeof(Joycon.Button)) as Joycon.Button[];

    private List<Joycon> m_joycons;
    private Joycon m_joycon;
    //============================================================

    [SerializeField] MiniGame m_miniGame;
    [SerializeField] GameObject m_gameClearObject;

    //キーボード操作用
    private Vector3 m_shamAccel;

    // 鈴木追加：通信プレイをキーボードで遊ぶとき用（S キーを押すと振り下ろす）
    [Header("鈴木追加：キーボード（S キーで振り下ろす）")]
    [SerializeField] float m_suzukiSwingTime = 0.3f;   // 1 回押したときに振り下ろし続ける時間（秒）
    [SerializeField] float m_suzukiSwingPower = 2.0f;  // 振り下ろしの強さ（スコア = 強さ × 100）
    int m_suzukiSeenDowns = -1;
    float m_suzukiSwingTimer;



    public override void Activate()
    {
        m_shamAccel = Vector3.zero; // 変更 Sawada
        m_suzukiSeenDowns = -1; m_suzukiSwingTimer = 0f; // 鈴木追加
        if (IsNetworkControlled) { m_joycon = null; return; }

        //デバッグ用: キーボード操作が有効の場合、ジョイコンの初期化を停止
        JoyconManager joyconManager = GameObject.FindFirstObjectByType<JoyconManager>();
        if (joyconManager == null || joyconManager.GetIsKeyboardPlay() || JoyconManager.Instance == null) // 鈴木追加：JoyconManager がないときも止まらないように
        {
            return;
        }

        //============================================================
        // JoyCon初期化
        //============================================================
        m_joycons = JoyconManager.Instance.j;

        if (m_joycons == null || m_joycons.Count <= 0) return;

        m_joycon = m_joycons.First();
        
        //============================================================
    }

    public override void Deactivate()
    {
        m_joycon = null;

        transform.localEulerAngles = Vector3.zero;
    }

    public override void UpdateObject()
    {
        //========================================================================================
        bool hasJoycon = (IsNetworkControlled || m_joycon != null); // 変更 Sawada
        //ジョイコンが接続されている場合、キーボード操作処理を飛ばしジョイコン操作を行う
        if(!hasJoycon)
        {
            //--------------------------------------------
            // 疑似加速度（m_shamAccel）を Zキーで変化させる
            //--------------------------------------------
            if (Keyboard.current != null && Keyboard.current.zKey.isPressed)
            {
                // Zキー押しっぱなし → 徐々に振り下ろし方向へ（accel.y = -1 相当）
                m_shamAccel.y = Mathf.Clamp(m_shamAccel.y - Time.deltaTime * 1.2f, -2f, 0f);
            }
            else
            {
                // Zキー離す → 徐々に元の位置へ戻る（accel.y = 0 相当）
                m_shamAccel.y = Mathf.Clamp(m_shamAccel.y + Time.deltaTime * 1.1f, -1f, 0f);
            }

            // accel.y が 1.0 に近いほど「振り下ろし」と判定（元のロジックを流用）
            // ここでは Zキーで accel.y を擬似的に操作している

            //--------------------------------------------
            // 加速度に応じてオブジェクトの角度を補正
            //--------------------------------------------
            // y軸加速度が 1 の時 → z軸角度 -95°
            // 0 の時 → z軸角度 0°
            // 線形補間で滑らかに変化させる
            float TargetZ = Mathf.Lerp(0f, -95f, Mathf.Clamp01(-m_shamAccel.y));

            // 現在角度からスムーズに補正（好みで調整）
            float SmoothZ = Mathf.LerpAngle(transform.localEulerAngles.z, TargetZ, Time.deltaTime * 10f);

            transform.localEulerAngles = new Vector3(
                transform.localEulerAngles.x,
                transform.localEulerAngles.y,
                SmoothZ
            );

            return;
        }
        //========================================================================================

        // 鈴木追加：通信プレイをキーボードで遊んでいるとき
        if (IsNetworkControlled && NetworkInput.m_suzukiFromKeyboard)
        {
            SuzukiUpdateKeyboardSwing();
            return;
        }

        //--------------------------------------------
        // JoyConの加速度を取得
        //--------------------------------------------
        Vector3 accel = (IsNetworkControlled ? NetworkInput.m_acceleration : m_joycon.GetAccel()); // 変更 Sawada
        

        //ジョイコンがRの場合、加速度YとZの数値を反転
        if(!(IsNetworkControlled ? NetworkInput.m_isLeft : m_joycon.isLeft)) // 変更 Sawada
        {
            accel.y = -accel.y;
            accel.z = -accel.z;
        }
        // accel.y が 1.0 に近いほど「振り下ろし」と判定

        //--------------------------------------------
        // 加速度に応じてオブジェクトの角度を補正
        //--------------------------------------------
        // y軸加速度が 1 の時 → z軸角度 -95°
        // 0 の時 → z軸角度 0°
        // 線形補間で滑らかに変化させる
        float targetZ = Mathf.Lerp(0f, -95f, Mathf.Clamp01(-accel.y));

        // 現在角度からスムーズに補正（好みで調整）
        float smoothZ = Mathf.LerpAngle(transform.localEulerAngles.z, targetZ, Time.deltaTime * 10f);

        transform.localEulerAngles = new Vector3(
            transform.localEulerAngles.x,
            transform.localEulerAngles.y,
            smoothZ
        );
    }

    // 鈴木追加：S キーを押すたびに斧を振り下ろす（押した回数は MiniGameNetworkInput で届く）
    void SuzukiUpdateKeyboardSwing()
    {
        int downs = NetworkInput.m_suzukiKeyDowns;
        if (m_suzukiSeenDowns < 0 || downs < m_suzukiSeenDowns) m_suzukiSeenDowns = downs; // 最初・数え直しのとき
        if (downs > m_suzukiSeenDowns)
        {
            m_suzukiSeenDowns = downs;
            m_suzukiSwingTimer = m_suzukiSwingTime;
        }

        float dt = Time.deltaTime;
        if (m_suzukiSwingTimer > 0f)
        {
            m_suzukiSwingTimer -= dt;
            m_shamAccel.y = Mathf.MoveTowards(m_shamAccel.y, -m_suzukiSwingPower, 12f * dt); // 振り下ろす
        }
        else
        {
            m_shamAccel.y = Mathf.MoveTowards(m_shamAccel.y, 0f, 4f * dt); // 元の位置へ戻る
        }

        float targetZ = Mathf.Lerp(0f, -95f, Mathf.Clamp01(-m_shamAccel.y));
        float smoothZ = Mathf.LerpAngle(transform.localEulerAngles.z, targetZ, dt * 10f);
        transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, transform.localEulerAngles.y, smoothZ);
    }

    public void OnCollisionEnter(Collision collision)
    {
        if (m_miniGame == null || !m_miniGame.IsActive || m_miniGame.GetIsFinish() || // 変更 Sawada
            (IsNetworkControlled && !IsNetworkAuthority)) return;
        if(collision.gameObject == m_gameClearObject)
        {
            //ミニゲームクリアフラグ
            m_miniGame.FinishMiniGame();

            //========================================================================================
            bool hasJoycon = (IsNetworkControlled || m_joycon != null); // 変更 Sawada
            if (!hasJoycon)
            {
                float collisionPower = Mathf.Abs(m_shamAccel.y);

                Debug.Log($"CollisionSpeed:{collisionPower}");

                //--------------------------------------------
                // スコアとしてミニゲームに渡す
                //--------------------------------------------
                //加速度×100を今回スコアとする
                float debugScore = collisionPower * 100;
                m_miniGame.SetScore((int)debugScore);

                //デバッグ用疑似加速度を初期化
                m_shamAccel = Vector3.zero;

                return;
            }
            //========================================================================================

            //--------------------------------------------
            // JoyCon の加速度を取得（振り下ろし強さ）
            //--------------------------------------------
            Vector3 joyconAccel = (IsNetworkControlled ? NetworkInput.m_acceleration : m_joycon.GetAccel()); // 変更 Sawada
            if (IsNetworkControlled && NetworkInput.m_suzukiFromKeyboard) joyconAccel = m_shamAccel; // 鈴木追加：キーボードのときは振り下ろしの強さ
            float joyconPower = Mathf.Abs(joyconAccel.y);

            {//--------------------------------------------
             // 衝突強度（物理的な衝突の強さ）=> 今回未使用
             //--------------------------------------------
             //float collisionPower = collision.relativeVelocity.magnitude;

                //--------------------------------------------
                // JoyCon × 衝突強度 を合わせた総合パワー　=> 今回未使用
                //--------------------------------------------
                // 例：両方を掛け合わせることで「強く振って強く当てた」ほど高得点
                //float totalPower = collisionPower * joyconPower;

                //Debug.Log($"JoyConPower:{joyconPower}, CollisionPower:{collisionPower}, Total:{totalPower}");
            }

            Debug.Log($"JoyConPower:{joyconPower}");

            //--------------------------------------------
            // スコアとしてミニゲームに渡す
            //--------------------------------------------
            //加速度 => 1～2辺りになる(強く振り下ろすほど大きい)
            //加速度×100を今回スコアとする
            float score = joyconPower * 100;
            m_miniGame.SetScore((int)score);
        }
    }
}
