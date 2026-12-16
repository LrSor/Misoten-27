using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

//==================================================
// シーンを移るときに、そのシーンの JoyconManager がつないだ Joy-Con の接続を閉じる
//
// JoyconManager（ライブラリ）はシーンごとに Joy-Con をつなぎ直すが、
// アプリ終了時（OnApplicationQuit）しか接続を閉じない
// → タイトル → ゲーム → リザルト と移るたびに、前のシーンの接続と読み取りが残り、
//   同じ Joy-Con を何か所もで読み合って、入力が抜けたり残ったりする
//
// ・ライブラリの Detach() は Joy-Con 本体へ「簡易モードに戻す」命令を送る。
//   次のシーンが先につなぎ直していると、そちらまで壊してしまうので使わない
//   → 本体には何も送らず、このシーンの読み取りだけを止めて閉じる
// ・JoyconManager / Joycon（ライブラリ）は変更していない
// ・JoyconManager があるシーンには、読み込まれたときに自動で付く
//   （澤田さんのゲームシーンなど、このスクリプトを置いていないシーンでも閉じられる）
//==================================================
public class GAME_JOYCON_CLEANUP : MonoBehaviour
{
    private List<Joycon> m_joycons;

    void Start()
    {
        JoyconManager manager = JoyconManager.Instance;

        if (manager != null &&
            manager.gameObject.scene == gameObject.scene &&
            !manager.GetIsKeyboardPlay())
        {
            m_joycons = manager.j;
        }
    }

    void OnDestroy()
    {
        // アプリ終了時は JoyconManager が閉じるので何もしない
        if (m_joycons == null || s_isQuitting) return;

        foreach (Joycon joycon in m_joycons)
        {
            Release(joycon);
        }

        m_joycons = null;
    }

    //==================================================
    // Joy-Con 本体に命令を送らずに、読み取りを止めて閉じる
    //==================================================

    static readonly FieldInfo s_stopPolling =
        typeof(Joycon).GetField("stop_polling", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly FieldInfo s_pollThread =
        typeof(Joycon).GetField("PollThreadObj", BindingFlags.Instance | BindingFlags.NonPublic);

    static readonly FieldInfo s_handle =
        typeof(Joycon).GetField("handle", BindingFlags.Instance | BindingFlags.NonPublic);

    static void Release(Joycon joycon)
    {
        if (joycon == null || joycon.state <= Joycon.state_.DROPPED) return;

        // ライブラリの中身が想定と違うときは、何もしない（前のシーンの接続が残るだけ）
        if (s_stopPolling == null || s_handle == null)
        {
            Debug.LogWarning("GAME_JOYCON_CLEANUP: Joycon の中身が想定と違うので、接続を閉じられませんでした");
            return;
        }

        // 読み取りを止める
        s_stopPolling.SetValue(joycon, true);

        // 読み取り中（Joy-Con からの次の入力待ち）なら、少しだけ終わるのを待つ
        if (s_pollThread != null && s_pollThread.GetValue(joycon) is Thread thread && thread.IsAlive)
        {
            thread.Join(200);
        }

        // このシーンの分の接続だけ閉じる
        if (s_handle.GetValue(joycon) is IntPtr handle && handle != IntPtr.Zero)
        {
            HIDapi.hid_close(handle);
            s_handle.SetValue(joycon, IntPtr.Zero);
        }

        joycon.state = Joycon.state_.NOT_ATTACHED;
    }

    //==================================================

    static bool s_isQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_isQuitting = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    // シーンが読み込まれたら、そのシーンの JoyconManager に自動で付ける
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (JoyconManager manager in root.GetComponentsInChildren<JoyconManager>(true))
            {
                if (manager.GetComponent<GAME_JOYCON_CLEANUP>() == null)
                {
                    manager.gameObject.AddComponent<GAME_JOYCON_CLEANUP>();
                }
            }
        }
    }

    static void OnQuitting()
    {
        s_isQuitting = true;
    }
}
