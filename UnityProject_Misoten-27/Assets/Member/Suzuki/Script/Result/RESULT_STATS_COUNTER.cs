using System.Collections.Generic;
using Sawada.Cordex;
using UnityEngine;
using UnityEngine.SceneManagement;

//==================================================
// ゲーム中に「自分の」星と運動データを数える（RESULT_STATS に入れる）
//
// ・ゲームシーン（NetworkTestSession があるシーン）が読み込まれたら、自動でこのオブジェクトが作られる
//   → 澤田さんのゲームシーンには何も置かなくてよい
//
// ■ 星
//   ミニゲームの結果（澤田さんの MiniGameStateChanged）のうち、
//   自分が遊んだものの星を 1 回ずつ足す（同じミニゲームのやり直しも全部足す：★2 と ★3 なら 5）
//   足した合計は、自分のプレイヤーの PlayerScore（高橋さん）にも入れる
//   → 澤田さんの順位決め（PlayerScore の合計点で決まる）も、この星の合計で決まる
//
// ■ 運動データ
//   フィールドの端末（FieldDataReceiver）のデータが空になった瞬間に、
//   いちばん近くにいたプレイヤーが取ったとみなす。それが自分なら 1 足す
//
// ■ 見た目
//   全員の「今着ている装備」を記録しておく（リザルトの表彰台で、終了時の見た目にするため）
//   通信で他の人の装備も届いているので、自分の PC だけで全員分が分かる
//==================================================
public class RESULT_STATS_COUNTER : MonoBehaviour
{
    // この距離より遠いプレイヤーは「取った人」にしない（端末の取得範囲は 2.5m）
    const float PICKUP_DISTANCE = 3.5f;

    private NetworkTestSession m_session;
    private FieldDataReceiver[] m_receivers = new FieldDataReceiver[0];
    private int[] m_lastData = new int[0];
    private readonly HashSet<int> m_countedSessions = new HashSet<int>();
    private float m_armorTimer;

    //==================================================
    // ゲームシーンが読み込まれたら自動で作る
    //==================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        NetworkTestSession session = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            session = root.GetComponentInChildren<NetworkTestSession>(true);

            if (session != null) break;
        }

        if (session == null) return;

        GameObject counter = new GameObject("ResultStatsCounter (自動作成)");
        SceneManager.MoveGameObjectToScene(counter, scene);
        counter.AddComponent<RESULT_STATS_COUNTER>().m_session = session;
    }

    //==================================================

    void Start()
    {
        // 新しいゲームが始まったので 0 から数える
        RESULT_STATS.Reset();

        m_receivers = FindObjectsByType<FieldDataReceiver>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        m_lastData = new int[m_receivers.Length];

        for (int i = 0; i < m_receivers.Length; i++)
        {
            m_lastData[i] = m_receivers[i] != null ? m_receivers[i].DataId : 0;
        }

        if (m_session != null)
        {
            m_session.MiniGameStateChanged += OnMiniGameStateChanged;
        }
    }

    void OnDestroy()
    {
        if (m_session != null)
        {
            m_session.MiniGameStateChanged -= OnMiniGameStateChanged;
        }
    }

    void Update()
    {
        if (m_session == null) return;

        int localId = m_session.LocalMiniGamePlayerId;

        if (localId > 0)
        {
            RESULT_STATS.LocalPlayerNumber = localId;
        }

        UpdateData(localId);

        // 見た目（0.25 秒ごと。ゲームが終わってプレイヤーが消えたら、最後の記録が残る）
        m_armorTimer -= Time.unscaledDeltaTime;

        if (m_armorTimer <= 0f)
        {
            m_armorTimer = 0.25f;
            RecordArmors();
        }
    }

    // 各プレイヤー（"Network Player 番号"）の今の装備を記録する
    void RecordArmors()
    {
        foreach (Inventory inventory in FindObjectsByType<Inventory>(FindObjectsSortMode.None))
        {
            int playerNumber = GetPlayerNumber(inventory.transform);

            if (playerNumber > 0)
            {
                RESULT_STATS.SetArmor(playerNumber, inventory.GetCurrentArmor());
            }
        }
    }

    static int GetPlayerNumber(Transform target)
    {
        const string PREFIX = "Network Player ";

        for (Transform t = target; t != null; t = t.parent)
        {
            if (t.name.StartsWith(PREFIX) && int.TryParse(t.name.Substring(PREFIX.Length), out int id))
            {
                return id;
            }
        }

        return 0;
    }

    // 星：自分のミニゲームの結果が出たら、1 回だけ足す
    void OnMiniGameStateChanged(NetworkTestSession.MiniGamePacket packet)
    {
        if (packet == null ||
            m_session == null ||
            packet.m_phase != NetworkTestSession.MiniGamePhase.Result ||
            packet.m_player != m_session.LocalMiniGamePlayerId ||
            !m_countedSessions.Add(packet.m_session))
        {
            return;
        }

        RESULT_STATS.AddStars(packet.m_stars);

        // 順位用：自分の PlayerScore に「星の合計」を入れる
        //   PlayerScore はミニゲームごとに一番よい点だけを残す作りなので、
        //   ミニゲームを指定せず（null）、増えていく合計をまとめて 1 つとして入れる
        //   （合計は増える一方なので、毎回「今の合計」に置きかわる）
        PlayerScore score = m_session.LocalMiniGamePlayerScore;

        if (score != null)
        {
            score.SetMiniGameScore(null, RESULT_STATS.Stars);
        }
        else
        {
            Debug.LogWarning("RESULT_STATS_COUNTER: 自分の PlayerScore が見つからないので、順位に星が入りません");
        }
    }

    // 運動データ：端末のデータが空になった瞬間を見る
    void UpdateData(int localId)
    {
        // ゲーム中だけ数える（終了時に端末がまとめて空になるので）
        bool canCount = localId > 0 && m_session.CanAdvanceMatchTimer;

        for (int i = 0; i < m_receivers.Length; i++)
        {
            FieldDataReceiver receiver = m_receivers[i];

            if (receiver == null) continue;

            int data = receiver.DataId;

            if (canCount && m_lastData[i] > 0 && data == 0 &&
                FindNearestPlayer(receiver.transform.position) == localId)
            {
                RESULT_STATS.AddData();
            }

            m_lastData[i] = data;
        }
    }

    int FindNearestPlayer(Vector3 position)
    {
        int nearest = 0;
        float nearestDistance = PICKUP_DISTANCE * PICKUP_DISTANCE;

        for (int id = 1; id <= 4; id++)
        {
            if (!m_session.TryGetPlayerPosition(id, out Vector3 playerPosition)) continue;

            float distance = (playerPosition - position).sqrMagnitude;

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearest = id;
            }
        }

        return nearest;
    }
}
