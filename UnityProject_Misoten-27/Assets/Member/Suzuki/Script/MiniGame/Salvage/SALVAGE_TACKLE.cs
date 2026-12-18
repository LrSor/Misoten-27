using UnityEngine;

//==================================================
// 「漂流サルベージ」の釣り道具の見た目（竿・糸・うき・落とし物）
//
// ・SALVAGE_GAME から「投げる・待つ・チャンス・巻く・釣り上げ・糸が切れる」を伝えられて動く
// ・今は仮の見た目（カプセルや箱）。本番のモデルに差し替えるときは、
//   それぞれの Transform の子のモデルを差し替えればよい
//
//   竿の根元（m_rodPivot）を回して、竿を引っぱられたように曲げる
//   糸（m_line）は、竿の先からうきまで、細い箱を伸ばして表している
//==================================================
public class SALVAGE_TACKLE : MonoBehaviour
{
    enum STATE
    {
        IDLE,
        CAST,
        FLOAT,
        BITE,
        REEL,
        CATCH,
        SNAP,
    }

    [Header("竿")]
    [Tooltip("竿の根元（ここを回して竿を傾ける）")]
    [SerializeField]
    private Transform m_rodPivot;

    [Tooltip("竿の先（糸の出るところ）")]
    [SerializeField]
    private Transform m_rodTip;

    [Tooltip("引っぱられたとき、竿が前に倒れる角度（度）")]
    [SerializeField]
    private float m_rodPullAngle = 25f;

    [Header("糸")]
    [Tooltip("糸（細い箱。竿の先からうきまで伸ばす）")]
    [SerializeField]
    private Transform m_line;

    [Tooltip("糸の太さ（m）")]
    [SerializeField]
    private float m_lineWidth = 0.02f;

    [Header("うき・落とし物")]
    [SerializeField]
    private Transform m_bobber;

    [Tooltip("釣れる落とし物（巻いている間だけ見える）")]
    [SerializeField]
    private Transform m_item;

    [Tooltip("うきを投げる先（真ん中）")]
    [SerializeField]
    private Transform m_castTarget;

    [Tooltip("投げる先の左右のばらつき（m）")]
    [SerializeField]
    private float m_castRandomX = 3f;

    [Tooltip("巻き終わったときに、落とし物が来る場所（防波堤の手前）")]
    [SerializeField]
    private Transform m_reelEnd;

    [Tooltip("投げたときに、うきが飛ぶ高さ（m）")]
    [SerializeField]
    private float m_castHeight = 4f;

    [Tooltip("海面の高さ（このオブジェクトから見た Y）")]
    [SerializeField]
    private float m_waterHeight = 0f;

    [Tooltip("動く海面（あれば、うき・落とし物を波の高さに合わせて揺らす）")]
    [SerializeField]
    private SALVAGE_SEA m_sea;

    // その場所（このオブジェクトから見た位置）の波の高さ
    float WaveAt(Vector3 local)
    {
        return m_sea != null ? m_sea.GetHeight(transform.TransformPoint(local)) : 0f;
    }

    [Header("モデル（空欄なら仮の形のまま）")]
    [Tooltip("竿のモデル（MachiSuku_Fishing_Rod_v2）。竿の根元の子に出して、仮の竿は隠す")]
    [SerializeField]
    private GameObject m_rodModel;

    [Tooltip("竿のモデルの大きさ（モデルは 1m なので、仮の竿の長さ 2.6m に合わせる）")]
    [SerializeField]
    private float m_rodModelScale = 2.6f;

    [Tooltip("竿のモデルの位置のずれ（モデルの竿の軸を、根元の真上に合わせる）")]
    [SerializeField]
    private Vector3 m_rodModelOffset = new Vector3(0.177f, 0f, 0.044f);

    [Tooltip("竿のモデルを使うときの、竿の先（糸の出るところ）の位置（竿の根元から見た位置）")]
    [SerializeField]
    private Vector3 m_rodModelTip = new Vector3(0f, 2.58f, 0.18f);

    [Tooltip("釣れる物のモデル。1 回目のチャンスで釣れる物から順に（宝箱 → バッグ → 魚）")]
    [SerializeField]
    private GameObject[] m_itemModels;

    [Tooltip("釣れる物のモデルの大きさ（いちばん長いところの長さ。m）")]
    [SerializeField]
    private float m_itemModelSize = 0.9f;

    [Header("釣り上げたときのライト")]
    [Tooltip("釣り上げた物を照らすライトを出す")]
    [SerializeField]
    private bool m_useShowLight = true;

    [Tooltip("ライトの位置（Tackle から見た位置）。カメラの右上あたり")]
    [SerializeField]
    private Vector3 m_showLightPosition = new Vector3(1.4f, 4.2f, -3.0f);

    [SerializeField]
    private Color m_showLightColor = new Color(1f, 0.96f, 0.88f);

    [SerializeField]
    private float m_showLightIntensity = 3f;

    [SerializeField]
    private float m_showLightRange = 6f;

    private Light m_showLight;

    private GameObject[] m_itemInstances = new GameObject[0];
    private int m_itemIndex;

    private STATE m_state = STATE.IDLE;
    private float m_timer;
    private float m_duration;
    private Vector3 m_castFrom;
    private Vector3 m_landing;          // うきが着いた場所（ローカル）
    private float m_progress;
    private float m_tension;
    private Quaternion m_rodStartRotation;
    private Vector3 m_itemStart;
    private Vector3 m_itemCatchFrom;

    void Awake()
    {
        if (m_rodPivot != null)
        {
            m_rodStartRotation = m_rodPivot.localRotation;
        }

        CreateRodModel();
        CreateItemModels();
        CreateShowLight();

        ResetTackle();
    }

    //==================================================
    // SALVAGE_GAME から呼ぶ
    //==================================================

    // 最初の状態に戻す（うきは竿の先、落とし物は隠す）
    public void ResetTackle()
    {
        m_state = STATE.IDLE;
        m_progress = 0f;
        m_tension = 0f;

        SetShowLight(false);

        if (m_item != null)
        {
            m_item.gameObject.SetActive(false);
        }

        if (m_bobber != null && m_rodTip != null)
        {
            m_bobber.gameObject.SetActive(true);
            m_bobber.position = m_rodTip.position;
        }

        if (m_line != null)
        {
            m_line.gameObject.SetActive(true);
        }
    }

    // 投げる
    public void Cast(float seconds)
    {
        ResetTackle();

        m_state = STATE.CAST;
        m_timer = 0f;
        m_duration = Mathf.Max(0.1f, seconds);

        m_castFrom = m_rodTip != null ? transform.InverseTransformPoint(m_rodTip.position) : Vector3.zero;

        Vector3 target = m_castTarget != null ? m_castTarget.localPosition : new Vector3(0f, 0f, 10f);
        target.x += Random.Range(-m_castRandomX, m_castRandomX);
        target.y = m_waterHeight;
        m_landing = target;
    }

    // うきがプカプカ
    public void Float()
    {
        m_state = STATE.FLOAT;
        m_timer = 0f;
    }

    // チャンス（うきが沈む）
    public void Bite()
    {
        m_state = STATE.BITE;
        m_timer = 0f;
    }

    // 引っかかった（落とし物が見える）
    // 次に釣れる物（0 = 1 番目のモデル）。Hook の前に呼ぶ
    public void SetItemIndex(int index)
    {
        m_itemIndex = Mathf.Max(0, index);
    }

    public void Hook()
    {
        m_state = STATE.REEL;
        m_progress = 0f;
        m_tension = 0f;

        if (m_item != null)
        {
            m_item.gameObject.SetActive(true);
            ShowItemModel();
            m_item.localRotation = Quaternion.identity;
            m_itemStart = m_landing + Vector3.down * 0.4f;
            m_item.localPosition = m_itemStart;
        }
    }

    // 巻いている（progress：0～1 の進み具合、tension：0～1 の引っぱられ具合）
    public void SetReel(float progress, float tension)
    {
        m_progress = Mathf.Clamp01(progress);
        m_tension = Mathf.Clamp01(tension);
    }

    // 釣り上げた（落とし物が竿の先まで飛び上がる）
    public void Catch()
    {
        m_state = STATE.CATCH;
        m_timer = 0f;
        m_tension = 0f;

        if (m_item != null)
        {
            m_itemCatchFrom = m_item.localPosition;
        }

        SetShowLight(true);
    }

    // 糸が切れた（落とし物は沈み、糸が消える）
    public void Snap()
    {
        m_state = STATE.SNAP;
        m_timer = 0f;
        m_tension = 0f;

        if (m_line != null)
        {
            m_line.gameObject.SetActive(false);
        }
    }

    //==================================================
    // 動き
    //==================================================

    void Update()
    {
        float deltaTime = Time.deltaTime;
        m_timer += deltaTime;

        Vector3 bobber = m_landing;

        switch (m_state)
        {
            case STATE.IDLE:
                bobber = m_rodTip != null ? transform.InverseTransformPoint(m_rodTip.position) : Vector3.zero;
                break;

            case STATE.CAST:
            {
                // 竿の先から放物線を描いて飛ぶ
                float t = Mathf.Clamp01(m_timer / m_duration);
                bobber = Vector3.Lerp(m_castFrom, m_landing, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * m_castHeight);

                if (t >= 1f)
                {
                    m_state = STATE.FLOAT;
                    m_timer = 0f;
                }
                break;
            }

            case STATE.FLOAT:
                // プカプカ
                bobber = m_landing + Vector3.up * (Mathf.Sin(m_timer * 2.5f) * 0.06f + WaveAt(m_landing));
                break;

            case STATE.BITE:
                // グッと沈んで、ピクピク動く
                bobber = m_landing + Vector3.down * 0.25f + Vector3.up * WaveAt(m_landing) +
                         new Vector3(Mathf.Sin(m_timer * 30f) * 0.04f, Mathf.Sin(m_timer * 23f) * 0.05f, 0f);
                break;

            case STATE.REEL:
            {
                Vector3 end = m_reelEnd != null ? m_reelEnd.localPosition : Vector3.zero;
                end.y = m_waterHeight;

                // 引っぱられているほど、左右にゆれる
                float shake = Mathf.Lerp(0.03f, 0.25f, m_tension);
                Vector3 wobble = new Vector3(Mathf.Sin(m_timer * 9f) * shake, 0f, 0f);

                bobber = Vector3.Lerp(m_landing, end, m_progress) + wobble;
                bobber.y += WaveAt(bobber);

                if (m_item != null)
                {
                    m_item.localPosition = bobber + Vector3.down * 0.4f;
                    m_item.Rotate(0f, 40f * deltaTime, 0f, Space.Self);
                }
                break;
            }

            case STATE.CATCH:
            {
                // 落とし物が竿の先へ飛び上がる
                float t = Mathf.Clamp01(m_timer / 0.8f);
                Vector3 tip = m_rodTip != null ? transform.InverseTransformPoint(m_rodTip.position) : Vector3.zero;
                Vector3 target = tip + Vector3.down * 0.8f;

                if (m_item != null)
                {
                    m_item.localPosition = Vector3.Lerp(m_itemCatchFrom, target, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 2f);
                }

                bobber = m_item != null ? m_item.localPosition + Vector3.up * 0.4f : target;
                break;
            }

            case STATE.SNAP:
                // 落とし物は沈んでいく、うきはその場でプカプカ
                if (m_item != null)
                {
                    m_item.localPosition += Vector3.down * (deltaTime * 1.5f);

                    if (m_timer > 1f)
                    {
                        m_item.gameObject.SetActive(false);
                    }
                }

                bobber = (m_bobber != null ? transform.InverseTransformPoint(m_bobber.position) : m_landing);
                bobber.y = m_waterHeight + Mathf.Sin(m_timer * 2.5f) * 0.06f + WaveAt(bobber);
                break;
        }

        if (m_bobber != null)
        {
            m_bobber.position = transform.TransformPoint(bobber);
        }

        UpdateRod();
        UpdateCrank();
        UpdateLine();
    }

    // 竿を傾ける（引っぱられ具合と、チャンスのときのピクピク）
    //==================================================
    // モデル
    //==================================================

    // 竿：仮の竿を隠して、モデルを根元の子に出す
    void CreateRodModel()
    {
        if (m_rodModel == null || m_rodPivot == null)
        {
            return;
        }

        foreach (Renderer renderer in m_rodPivot.GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }

        GameObject rod = Instantiate(m_rodModel, m_rodPivot);
        rod.name = "RodModel";
        rod.transform.localPosition = m_rodModelOffset;
        rod.transform.localRotation = Quaternion.identity;
        rod.transform.localScale = Vector3.one * m_rodModelScale;

        if (m_rodTip != null)
        {
            m_rodTip.localPosition = m_rodModelTip;
        }

        SetupCrank(rod.transform);
    }

    //==================================================
    // リールのハンドルを回す（巻いた分だけ回る）
    //==================================================

    [Header("リールのハンドル")]
    [Tooltip("最後まで巻いたときに、ハンドルが何回転するか")]
    [SerializeField] private float m_crankTurns = 15f;

    [Tooltip("回るハンドルの部品の名前（竿のモデルの中の名前）")]
    [SerializeField] private string[] m_crankPartNames = { "Crank_Arm", "Crank_Knob" };

    [Tooltip("ハンドルが回る中心の部品の名前（リールの軸のふた）")]
    [SerializeField] private string m_crankCenterName = "Reel_Spool_Cap";

    private Transform m_crankRod;
    private Transform[] m_crankParts = new Transform[0];
    private Vector3[] m_crankPositions = new Vector3[0];
    private Quaternion[] m_crankRotations = new Quaternion[0];
    private Vector3 m_crankPivot;
    private float m_crankAngle;
    private float m_crankLastProgress;

    void SetupCrank(Transform rod)
    {
        var parts = new System.Collections.Generic.List<Transform>();

        foreach (string name in m_crankPartNames)
        {
            Transform part = FindChildDeep(rod, name);
            if (part != null) parts.Add(part);
        }

        m_crankRod = rod;
        m_crankParts = parts.ToArray();
        m_crankPositions = new Vector3[m_crankParts.Length];
        m_crankRotations = new Quaternion[m_crankParts.Length];

        for (int i = 0; i < m_crankParts.Length; i++)
        {
            m_crankPositions[i] = m_crankParts[i].localPosition;
            m_crankRotations[i] = m_crankParts[i].localRotation;
        }

        // 回る中心：リールの軸のふたの見た目の真ん中（竿のモデルから見た位置）
        Transform center = FindChildDeep(rod, m_crankCenterName);
        Renderer centerRenderer = center != null ? center.GetComponentInChildren<Renderer>() : null;
        m_crankPivot = centerRenderer != null ? rod.InverseTransformPoint(centerRenderer.bounds.center) : Vector3.zero;
    }

    void UpdateCrank()
    {
        if (m_crankRod == null || m_crankParts.Length == 0) return;

        // 巻いている間は、巻いた分だけ回す
        if (m_state == STATE.REEL)
        {
            m_crankAngle += Mathf.Max(0f, m_progress - m_crankLastProgress) * m_crankTurns * 360f;
            m_crankLastProgress = m_progress;
        }
        else
        {
            m_crankLastProgress = 0f;
        }

        // 竿のモデルの横の軸（リールの軸）のまわりに回す
        Quaternion q = Quaternion.AngleAxis(m_crankAngle, Vector3.right);

        for (int i = 0; i < m_crankParts.Length; i++)
        {
            Transform part = m_crankParts[i];
            if (part == null) continue;

            Transform parent = part.parent;
            Vector3 baseInRod = m_crankRod.InverseTransformPoint(parent.TransformPoint(m_crankPositions[i]));
            Vector3 rotated = m_crankPivot + q * (baseInRod - m_crankPivot);
            part.localPosition = parent.InverseTransformPoint(m_crankRod.TransformPoint(rotated));

            Quaternion rodToParent = Quaternion.Inverse(parent.rotation) * m_crankRod.rotation;
            part.localRotation = rodToParent * q * Quaternion.Inverse(rodToParent) * m_crankRotations[i];
        }
    }

    static Transform FindChildDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }

        return null;
    }

    // 釣れる物：仮の箱を隠して、モデルを全部出しておく（使う物だけ表示する）
    void CreateItemModels()
    {
        if (m_item == null || m_itemModels == null || m_itemModels.Length == 0)
        {
            return;
        }

        foreach (Renderer renderer in m_item.GetComponentsInChildren<Renderer>())
        {
            renderer.enabled = false;
        }

        // 仮の箱の大きさが子にうつらないように戻す
        m_item.localScale = Vector3.one;
        m_item.localRotation = Quaternion.identity;

        m_itemInstances = new GameObject[m_itemModels.Length];

        for (int i = 0; i < m_itemModels.Length; i++)
        {
            if (m_itemModels[i] == null) continue;

            GameObject item = Instantiate(m_itemModels[i], m_item);
            item.name = "ItemModel_" + m_itemModels[i].name;
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = Vector3.one;

            // 大きさをそろえて、真ん中を落とし物の位置に合わせる
            Bounds bounds = new Bounds();
            bool hasBounds = false;

            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
            {
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }

            if (hasBounds)
            {
                Vector3 size = bounds.size;
                float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                float scale = longest > 0.0001f ? m_itemModelSize / longest : 1f;
                Vector3 center = m_item.InverseTransformPoint(bounds.center);

                item.transform.localScale = Vector3.one * scale;
                item.transform.localPosition = -center * scale;
            }

            item.SetActive(false);
            m_itemInstances[i] = item;
        }
    }

    // 釣り上げた物を照らすライト（釣り上げたときだけ点ける）
    void CreateShowLight()
    {
        if (!m_useShowLight) return;

        GameObject lightObject = new GameObject("CatchShowLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = m_showLightPosition;

        m_showLight = lightObject.AddComponent<Light>();
        m_showLight.type = LightType.Point;
        m_showLight.color = m_showLightColor;
        m_showLight.intensity = m_showLightIntensity;
        m_showLight.range = m_showLightRange;
        m_showLight.shadows = LightShadows.None;
        m_showLight.enabled = false;
    }

    void SetShowLight(bool isOn)
    {
        if (m_showLight != null) m_showLight.enabled = isOn;
    }

    void ShowItemModel()
    {
        if (m_itemInstances.Length == 0) return;

        int index = Mathf.Clamp(m_itemIndex, 0, m_itemInstances.Length - 1);

        for (int i = 0; i < m_itemInstances.Length; i++)
        {
            if (m_itemInstances[i] != null) m_itemInstances[i].SetActive(i == index);
        }
    }

    void UpdateRod()
    {
        if (m_rodPivot == null)
        {
            return;
        }

        float angle = m_rodPullAngle * m_tension;

        if (m_state == STATE.BITE)
        {
            angle += 6f + Mathf.Sin(m_timer * 30f) * 3f;
        }
        else if (m_state == STATE.REEL)
        {
            angle += 4f + Mathf.Sin(m_timer * 12f) * (1f + m_tension * 4f);
        }

        m_rodPivot.localRotation = m_rodStartRotation * Quaternion.Euler(angle, 0f, 0f);
    }

    // 糸を、竿の先からうきまで伸ばす
    void UpdateLine()
    {
        if (m_line == null || m_rodTip == null || m_bobber == null || !m_line.gameObject.activeSelf)
        {
            return;
        }

        Vector3 from = m_rodTip.position;
        Vector3 to = m_bobber.position;
        Vector3 direction = to - from;
        float length = direction.magnitude;

        if (length < 0.001f)
        {
            m_line.localScale = Vector3.zero;
            return;
        }

        m_line.position = (from + to) * 0.5f;
        m_line.rotation = Quaternion.LookRotation(direction);

        // 親の大きさの影響を受けないように、ワールドでの大きさに合わせる
        Vector3 parentScale = m_line.parent != null ? m_line.parent.lossyScale : Vector3.one;
        m_line.localScale = new Vector3(
            m_lineWidth / Mathf.Max(0.0001f, parentScale.x),
            m_lineWidth / Mathf.Max(0.0001f, parentScale.y),
            length / Mathf.Max(0.0001f, parentScale.z));
    }
}
