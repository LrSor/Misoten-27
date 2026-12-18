using UnityEngine;

//==================================================
// 「落書きクリーンアップ」のモップ
//
// ・振っている間は、画面の下からモップがニョキニョキ出てくる
//   振るのをやめると、また下に引っ込む
// ・1 回振るごとに、モップが左右にゴシゴシ動く
// ・カメラの子に置いて使う（画面に対して出し入れするため）
//==================================================
public class GRAFFITI_MOP : MonoBehaviour
{
    [Tooltip("見る入力")]
    [SerializeField]
    private SHAKE_INPUT m_input;

    [Header("出し入れ")]
    [Tooltip("引っ込んでいるときの高さ（カメラから見た Y）")]
    [SerializeField]
    private float m_hiddenY = -1.9f;

    [Tooltip("出ているときの高さ（カメラから見た Y）")]
    [SerializeField]
    private float m_shownY = -0.75f;

    [Tooltip("最後に振ってから、何秒で引っ込むか")]
    [SerializeField]
    private float m_showTime = 0.6f;

    [Tooltip("出し入れの速さ")]
    [SerializeField]
    private float m_moveSmoothness = 10f;

    [Header("ゴシゴシ")]
    [Tooltip("左右に傾く角度（度）")]
    [SerializeField]
    private float m_swishAngle = 25f;

    [Tooltip("左右に動く幅（m）")]
    [SerializeField]
    private float m_swishWidth = 0.15f;

    [Tooltip("傾きが変わる速さ")]
    [SerializeField]
    private float m_swishSmoothness = 18f;

    [Header("こする動き（1 回振るごとに、端から端へゴシッとこする）")]
    [Tooltip("1 回こするのにかかる時間（秒）")]
    [SerializeField]
    private float m_strokeTime = 0.22f;

    [Tooltip("こするとき、壁の方へ押しこむ距離（m）")]
    [SerializeField]
    private float m_pushDepth = 0.18f;

    [Tooltip("押しこんだときに、モップが前に傾く角度（度）")]
    [SerializeField]
    private float m_pushTilt = 12f;

    [Tooltip("押しこんだときに、モップがつぶれる量（0～1）")]
    [SerializeField]
    private float m_squash = 0.08f;

    [Tooltip("泡・しぶき（GRAFFITI_FX）。空欄なら出さない")]
    [SerializeField]
    private GRAFFITI_FX m_fx;

    private float m_strokeT = 1f;
    private float m_strokeFrom;
    private float m_strokeTo;
    private bool m_scrubbed = true;

    [Header("モデル（空欄なら仮の形のまま）")]
    [Tooltip("モップのモデル（Mop）。このオブジェクトの子に出して、仮のモップは隠す")]
    [SerializeField]
    private GameObject m_model;

    [Tooltip("モデルの位置（モップの頭が来る場所。このオブジェクトから見た位置）")]
    [SerializeField]
    private Vector3 m_modelOffset = new Vector3(0f, 1.0f, 0f);

    [Tooltip("柄の傾き（度）。0 で柄がまっすぐ下、90 で柄が手前（カメラ側）に寝る")]
    [SerializeField]
    private float m_modelTilt = 53f;

    [Tooltip("モデルの大きさ（モデルは長さ 1m）")]
    [SerializeField]
    private float m_modelScale = 1.2f;

    private Vector3 m_startLocalPosition;
    private float m_lastSwingTime = -999f;
    private int m_side = 1;
    private float m_angle;
    private float m_offsetX;

    void Awake()
    {
        CreateModel();

        m_startLocalPosition = transform.localPosition;
        ResetMop();
    }

    void OnEnable()
    {
        if (m_input != null)
        {
            m_input.Swung += OnSwung;
        }
    }

    void OnDisable()
    {
        if (m_input != null)
        {
            m_input.Swung -= OnSwung;
        }
    }

    void OnSwung(float point)
    {
        Swing();
    }

    // 1 回振った（通信中の Client からも呼ぶ）
    public void Swing()
    {
        m_lastSwingTime = Time.time;
        m_side = -m_side;

        // 今いるところから、反対の端へこする
        m_strokeFrom = m_offsetX;
        m_strokeTo = m_swishWidth * m_side;
        m_strokeT = 0f;
        m_scrubbed = false;
    }

    // 通信中の Client 用：ミニゲーム中か
    // （Client では SHAKE_INPUT が動かないので、IsActive の代わりにこれを使う）
    private bool m_viewActive;

    public void SetViewActive(bool isActive)
    {
        m_viewActive = isActive;

        if (!isActive)
        {
            ResetMop();
        }
    }

    // モデル：仮のモップを隠して、モデルを子に出す
    //   モデルは床用のモップ（柄の先に平らな頭）なので、
    //   頭の平らな面が壁（前）を向くように、柄を手前・下へ傾けて持たせる
    void CreateModel()
    {
        if (m_model == null) return;

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }

        GameObject model = Instantiate(m_model, transform);
        model.name = "MopModel";

        float tilt = m_modelTilt * Mathf.Deg2Rad;
        Vector3 handleDirection = new Vector3(0f, -Mathf.Cos(tilt), -Mathf.Sin(tilt)); // 頭 → 柄の向き

        // モデルの上（柄の向き）を handleDirection に、モデルの前（頭の横幅の向き）を横（右）に
        model.transform.localRotation = Quaternion.LookRotation(Vector3.right, handleDirection);
        model.transform.localPosition = m_modelOffset;
        model.transform.localScale = Vector3.one * m_modelScale;
    }

    // 引っ込めた状態に戻す
    public void ResetMop()
    {
        m_lastSwingTime = -999f;
        m_angle = 0f;
        m_offsetX = 0f;
        m_strokeT = 1f;
        m_scrubbed = true;

        transform.localPosition = new Vector3(m_startLocalPosition.x, m_hiddenY, m_startLocalPosition.z);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    void Update()
    {
        float deltaTime = Time.deltaTime;

        bool isShown =
            ((m_input != null && m_input.IsActive) || m_viewActive) &&
            Time.time - m_lastSwingTime <= m_showTime;

        // 出し入れ
        Vector3 position = transform.localPosition;
        float targetY = isShown ? m_shownY : m_hiddenY;
        position.y = Mathf.Lerp(position.y, targetY, 1f - Mathf.Exp(-deltaTime * m_moveSmoothness));

        // ゴシゴシ：1 回振るごとに、端から端へ「押しこみながら」こする
        m_strokeT = Mathf.Min(1f, m_strokeT + deltaTime / Mathf.Max(0.05f, m_strokeTime));
        float e = 1f - Mathf.Pow(1f - m_strokeT, 3f);      // 速く動き出して、端でゆっくり止まる
        float press = isShown ? Mathf.Sin(e * Mathf.PI) : 0f; // こすっている真ん中で一番押しこむ
        float t = 1f - Mathf.Exp(-deltaTime * m_swishSmoothness);

        if (isShown)
        {
            m_offsetX = Mathf.Lerp(m_strokeFrom, m_strokeTo, e);
            // 動く向きに柄を倒す（こする先へ頭が引っぱられる感じ）
            float targetAngle = m_swishAngle * Mathf.Lerp(-m_side, m_side, e);
            m_angle = Mathf.Lerp(m_angle, targetAngle, t);
        }
        else
        {
            m_offsetX = Mathf.Lerp(m_offsetX, 0f, t);
            m_angle = Mathf.Lerp(m_angle, 0f, t);
        }

        // こすっている途中で、壁に泡としぶきを出す
        if (isShown && !m_scrubbed && e >= 0.4f)
        {
            m_scrubbed = true;

            if (m_fx != null && transform.parent != null)
            {
                Vector3 head = transform.TransformPoint(m_modelOffset);
                m_fx.ScrubFromView(transform.parent.position, head, m_side);
            }
        }

        // 出ている間は、少しだけゆらゆら
        float bob = isShown ? Mathf.Sin(Time.time * 9f) * 0.015f : 0f;

        position.x = m_startLocalPosition.x + m_offsetX;
        position.y += bob;
        position.z = m_startLocalPosition.z + m_pushDepth * press;
        transform.localPosition = position;
        transform.localRotation = Quaternion.Euler(m_pushTilt * press, 0f, -m_angle);
        transform.localScale = new Vector3(1f + m_squash * press, 1f - m_squash * 0.75f * press, 1f);
    }
}
