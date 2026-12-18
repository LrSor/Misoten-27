using System.Collections.Generic;
using UnityEngine;

//==================================================
// 「落書きクリーンアップ」の落書きされた壁
//
// ・きれい度（0～1）に合わせて、落書きの色がだんだん壁の色に近づいて消えていく
//   （汚れの 5 段階は GRAFFITI_GAME が決めて、ここに伝える）
// ・今は仮の見た目：「落書き」の子の板（PLACEHOLDER_COLOR 付き）が落書き
//
// ■ 壁の絵（6_Level5 ～ 6_Level1）
//   ・「壁の絵を出す板」の絵を、汚れの段階に合わせて差しかえる
//   ・「段階ごとの壁の絵」は汚れがひどい順（Level5 → … → Level1）。最後の 1 枚が、きれいになったとき
//   ・ここに絵が入っているときは、仮の落書き（色の板）は使わない
//
// ■ 本番の絵ができたら（物ごと切り替えたいとき）
//   ・「段階ごとに切り替える物」に、汚れの段階ごとの絵（汚れがひどい順）を入れると、
//     その段階のものだけ表示される
//   ・仮の落書き（「落書き」の子）は消してよい
//==================================================
public class GRAFFITI_WALL : MonoBehaviour
{
    [Header("仮の落書き")]
    [Tooltip("仮の落書きの親（子の PLACEHOLDER_COLOR の色を変えていく）")]
    [SerializeField]
    private Transform m_graffitiRoot;

    [Tooltip("きれいになったときの色（壁の色）")]
    [SerializeField]
    private Color m_wallColor = new Color(0.62f, 0.62f, 0.6f);

    [Tooltip("色が変わるときの、なめらかさ")]
    [SerializeField]
    private float m_fadeSmoothness = 6f;

    [Header("壁の絵（汚れがひどい順。最後の 1 枚がきれいになったとき）")]
    [Tooltip("壁の絵を出す板")]
    [SerializeField]
    private Renderer m_pictureRenderer;

    [Tooltip("段階ごとの壁の絵（6_Level5, 6_Level4, … , 6_Level1 の順）")]
    [SerializeField]
    private Texture[] m_pictureTextures;

    [Header("演出")]
    [Tooltip("ふき取る演出・泡など（GRAFFITI_FX）。空欄なら絵がパッと切りかわる")]
    [SerializeField]
    private GRAFFITI_FX m_fx;

    private MaterialPropertyBlock m_pictureBlock;
    private int m_pictureIndex = -1;

    [Header("本番の絵（汚れがひどい順。空欄でもよい）")]
    [Tooltip("段階ごとに切り替える物。きれい度に合わせて 1 つだけ表示する")]
    [SerializeField]
    private GameObject[] m_stageObjects;

    private readonly List<PLACEHOLDER_COLOR> m_pieces = new List<PLACEHOLDER_COLOR>();
    private readonly List<Color> m_startColors = new List<Color>();

    private float m_targetRate;
    private float m_rate;

    void Awake()
    {
        if (m_graffitiRoot != null)
        {
            foreach (PLACEHOLDER_COLOR piece in m_graffitiRoot.GetComponentsInChildren<PLACEHOLDER_COLOR>(true))
            {
                m_pieces.Add(piece);
                m_startColors.Add(piece.Color);
            }
        }
    }

    // きれい度（0 = 汚れたまま、1 = 全部きれい）
    public void SetCleanRate(float rate)
    {
        m_targetRate = Mathf.Clamp01(rate);
        UpdateStageObjects();
        UpdatePicture();
    }

    // 最初の汚れた状態に戻す
    public void ResetWall()
    {
        if (m_fx != null) m_fx.ResetFx();

        m_targetRate = 0f;
        m_rate = 0f;
        ApplyColor();
        UpdateStageObjects();
        UpdatePicture();
    }

    // きれい度に合わせて、壁の絵を差しかえる
    //   絵が 5 枚なら、きれい度 0 → 1 枚目（Level5）、0.25 → 2 枚目、… 、1 → 5 枚目（Level1）
    void UpdatePicture()
    {
        if (m_pictureRenderer == null || m_pictureTextures == null || m_pictureTextures.Length == 0)
        {
            return;
        }

        int index = Mathf.Clamp(
            Mathf.RoundToInt(m_targetRate * (m_pictureTextures.Length - 1)),
            0, m_pictureTextures.Length - 1);

        if (index == m_pictureIndex || m_pictureTextures[index] == null)
        {
            return;
        }

        // 汚れが落ちたとき（絵が先に進んだとき）は、前の絵からふき取るように入れかえる
        Texture previous = m_pictureIndex >= 0 && m_pictureIndex < m_pictureTextures.Length ? m_pictureTextures[m_pictureIndex] : null;
        bool isWipe = m_fx != null && previous != null && index > m_pictureIndex;

        m_pictureIndex = index;

        if (isWipe) m_fx.Wipe(previous);

        if (m_pictureBlock == null)
        {
            m_pictureBlock = new MaterialPropertyBlock();
        }

        m_pictureRenderer.GetPropertyBlock(m_pictureBlock);
        m_pictureBlock.SetTexture("_BaseMap", m_pictureTextures[index]);   // URP
        m_pictureBlock.SetTexture("_MainTex", m_pictureTextures[index]);
        m_pictureRenderer.SetPropertyBlock(m_pictureBlock);
    }

    void Update()
    {
        if (Mathf.Approximately(m_rate, m_targetRate))
        {
            return;
        }

        m_rate = Mathf.Lerp(m_rate, m_targetRate, 1f - Mathf.Exp(-Time.deltaTime * m_fadeSmoothness));

        if (Mathf.Abs(m_rate - m_targetRate) < 0.002f)
        {
            m_rate = m_targetRate;
        }

        ApplyColor();
    }

    void ApplyColor()
    {
        for (int i = 0; i < m_pieces.Count; i++)
        {
            if (m_pieces[i] == null)
            {
                continue;
            }

            m_pieces[i].Color = Color.Lerp(m_startColors[i], m_wallColor, m_rate);

            // 全部きれいになったら消す
            m_pieces[i].gameObject.SetActive(m_rate < 0.999f);
        }
    }

    void UpdateStageObjects()
    {
        if (m_stageObjects == null || m_stageObjects.Length == 0)
        {
            return;
        }

        int index = Mathf.Clamp(
            Mathf.FloorToInt(m_targetRate * m_stageObjects.Length),
            0, m_stageObjects.Length - 1);

        // 全部きれいなら、どれも出さない
        bool isClean = m_targetRate >= 0.999f;

        for (int i = 0; i < m_stageObjects.Length; i++)
        {
            if (m_stageObjects[i] != null)
            {
                m_stageObjects[i].SetActive(!isClean && i == index);
            }
        }
    }
}
