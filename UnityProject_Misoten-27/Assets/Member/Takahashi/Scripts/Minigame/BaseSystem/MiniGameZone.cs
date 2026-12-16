using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Linq;

//ミニゲーム開始ゾーン
//
public class MiniGameZone : MonoBehaviour
{
    //============================================================
    // JoyCon関連
    //============================================================
    private static readonly Joycon.Button[] m_buttons =
        Enum.GetValues(typeof(Joycon.Button)) as Joycon.Button[];

    private List<Joycon> m_joycons;
    private Joycon m_joycon;
    //private Joycon m_joyconR;
    private Joycon.Button? m_pressedButtonL;
    //private Joycon.Button? m_pressedButtonR;
    //============================================================

    [Header("ミニゲーム管理用オブジェクト")]
    [SerializeField] MiniGameSystem m_system;
    public MiniGameSystem System => m_system; // 変更 Sawada
    private bool NetworkOwnsScene => Sawada.Cordex.NetworkTestSession.HasMiniGameNetworking(gameObject.scene);
    private bool m_isPlayingFlag = false;
    private GameObject m_playerObject;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        m_playerObject = null;
        if (NetworkOwnsScene) return; // 変更 Sawada

        //デバッグ用: キーボード操作が有効の場合、ジョイコンの初期化を停止
#if UNITY_EDITOR
        JoyconManager joyconManager = GameObject.FindFirstObjectByType<JoyconManager>();
        if (joyconManager.GetIsKeyboardPlay())
        {
            return;
        }
#endif

        //============================================================
        // JoyCon初期化
        //============================================================
        m_joycons = JoyconManager.Instance.j;

        if (m_joycons == null || m_joycons.Count <= 0) return;

        m_joycon = m_joycons.First();
        //============================================================
    }

    // Update is called once per frame
    void Update()
    {
        if (NetworkOwnsScene) return; // 変更 Sawada
        if (m_isPlayingFlag)
        {
            return;
        }

        // デバッグ用にエディタ上のみキーボード操作を受け付ける
        bool hasJoycon = (m_joycon != null);
        if(!hasJoycon )
        {
            if (m_playerObject && Keyboard.current.zKey.wasPressedThisFrame)
            {
                m_system.Activate(m_playerObject);
                m_isPlayingFlag = true;
            }
            return;
        }

        //L2ボタン入力でゲーム開始
        if (m_playerObject && m_joycon.GetButtonDown(Joycon.Button.SHOULDER_2))
        {
            //ミニゲーム起動(引数でプレイヤーオブジェクトを渡す)
            Debug.Log("ミニゲームシステム起動");
            m_system.Activate(m_playerObject);
            m_isPlayingFlag = true;
        }
    }


    //プレイヤー衝突判定
    public void OnCollisionEnter(Collision collision)
    {
        if(collision.gameObject.tag == "Player" && !m_isPlayingFlag && !m_playerObject)
        {
            //メンバ変数にプレイヤーオブジェクトを紐付け
            m_playerObject = collision.gameObject;
        }
    }

    public void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.tag == "Player")
        {
            Debug.Log("ミニゲームゾーンから離脱");

            if(collision.gameObject == m_playerObject)
            {
                m_isPlayingFlag = false;
                
                //メンバ変数に紐付けされたプレイヤーオブジェクトを解除
                m_playerObject = null;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // other がトリガーに入ったとき
        if (other.gameObject.tag == "Player" && !m_isPlayingFlag && !m_playerObject)
        {
            //メンバ変数にプレイヤーオブジェクトを紐付け
            m_playerObject = other.gameObject;

            m_system.SetPlayerObject(m_playerObject);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        // other がトリガーから出たとき
        if (other.gameObject.tag == "Player")
        {
            //Debug.Log("ミニゲームゾーンから離脱");

            if (other.gameObject == m_playerObject)
            {
                m_isPlayingFlag = false;

                //メンバ変数に紐付けされたプレイヤーオブジェクトを解除
                m_playerObject = null;
                m_system.ResetPlayerObject();
            }
        }
    }
}
