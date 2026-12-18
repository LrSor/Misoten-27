//using UnityEditor.Rendering;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class WaterSpline : MiniGameObject
{
    //============================================================
    // メンバ変数
    //============================================================
    [Header("ミニゲーム本体")] //不要なら削除しても良し
    [SerializeField] MiniGame m_miniGame;

    [Header("ホースオブジェクト")]
    [SerializeField] private Transform m_shootPoint;

    [Header("Water")]
    [SerializeField] private float m_distance = 5f;
    [SerializeField] private float m_height = 2f;
    [SerializeField] private int m_segmentCount = 30;
    [SerializeField] private LayerMask m_hitLayer;

    [Header("通常時の太さ(根本)")]
    [SerializeField] float m_defaultWidthStart = 1.0f;
    [Header("通常時の太さ(先端)")]
    [SerializeField] float m_defaultWidthEnd = 1.0f;
    [Header("強化時の太さ(根本)")]
    [SerializeField] float m_armoredWidthStart = 1.5f;
    [Header("強化時の太さ(先端)")]
    [SerializeField] float m_armoredWidthEnd = 2.0f;

    private LineRenderer m_lineRenderer;

    [SerializeField]
    private Transform m_endPoint;

    private AudioSource m_audioSource;

    [Header("水流パーティクル")]
    [SerializeField] ParticleSystem m_particle;
    private void Start()
    {
        m_lineRenderer = GetComponent<LineRenderer>();
        m_lineRenderer.positionCount = m_segmentCount;

        m_audioSource = GetComponent<AudioSource>();

        m_lineRenderer.enabled = false;

        //m_particle.Stop();
    }

    //オブジェクト初期化関数
    public override void Activate()
    {
        //gameObject.GetComponent<Renderer>().enabled = true;

        //m_lineRenderer = GetComponent<LineRenderer>();
        //m_lineRenderer.positionCount = m_segmentCount;

        //m_lineRenderer.enabled = true;

        if (m_miniGame.GetIsArmored())
        {
            m_lineRenderer.startWidth = m_armoredWidthStart;
            m_lineRenderer.endWidth = m_armoredWidthEnd;
        }
        else
        {
            m_lineRenderer.startWidth = m_defaultWidthStart;
            m_lineRenderer.endWidth = m_defaultWidthEnd;
        }

        m_particle.Play();

        m_audioSource.Play();
    }

    //オブジェクト終了関数
    public override void Deactivate()
    {
        m_audioSource.Stop();

        //gameObject.GetComponent<Renderer>().enabled = false;
        m_lineRenderer.enabled = false;

        m_particle.Stop();
    }

    //オブジェクト更新関数
    public override void UpdateObject()
    {
        DrawWater();
    }

    private void DrawWater()
    {
        if (m_shootPoint == null) return;

        Vector3 startPos = m_shootPoint.position;
        Vector3 forward = m_shootPoint.forward;

        Vector3 prevPos = startPos;

        FlowerBed waterHitFlowerBed = null;

        for (int i = 0; i < m_segmentCount; i++)
        {
            float t = i / (float)(m_segmentCount - 1);

            float x = t * m_distance;
            float y = 4f * m_height * t * (1f - t);

            Vector3 point =
                startPos +
                forward * x +
                -Vector3.forward * y;


            m_lineRenderer.SetPosition(i, point);

            if (i > 0)
            {
                Vector3 dir = point - prevPos;
                float len = dir.magnitude;

                if (Physics.Raycast(
                        prevPos,
                        dir.normalized,
                        out RaycastHit hit,
                        len,
                        m_hitLayer))
                {
                    FlowerBed target =
                        hit.collider.GetComponent<FlowerBed>();

                    if (target != null)
                    {
                        target.OnWaterHit();
                        waterHitFlowerBed = target;
                    }

                    break;
                }
            }

            m_miniGame.GetComponent<BlessedShower>().NotWaterHit(waterHitFlowerBed);

            prevPos = point;
        }
    }


    public override void ActivateGameClear()
    {
        base.ActivateGameClear();

        m_lineRenderer.enabled= false;
        m_audioSource.Stop();
    }

    /// <summary>
    /// ライン上の座標を取得
    /// t = 0～1
    /// </summary>
    public Vector3 GetPositionOnLine(float t)
    {
        if (m_lineRenderer.positionCount <= 1)
            return transform.position;

        int segmentCount = m_lineRenderer.positionCount - 1;

        float scaledT = t * segmentCount;

        int segmentIndex =
            Mathf.Clamp(Mathf.FloorToInt(scaledT), 0, segmentCount - 1);

        float localT = scaledT - segmentIndex;

        Vector3 p0 =
            m_lineRenderer.GetPosition(segmentIndex);

        Vector3 p1 =
            m_lineRenderer.GetPosition(segmentIndex + 1);

        return Vector3.Lerp(p0, p1, localT);
    }
}
