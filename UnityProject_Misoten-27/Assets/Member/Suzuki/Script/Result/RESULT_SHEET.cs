using System.Collections;
using UnityEngine;
using UnityEngine.UI;

//==================================================
// 業務評価シート（2D）と評価スタンプ
//
//   ② シートを表示 → 4項目を上から順番に表示
//        01 プレイヤー名 / 02 総合順位 / 03 獲得した星数 / 04 回収した運動データ数
//        （ランク・スコア・評価点・棒グラフは出さない）
//   ③ 右下にスタンプ：大きく出す → 少し縮んで「ドンッ」と押す（衝撃線と小さな星）
//
// 見た目（紙・文字・アイコン・スタンプの画像）は Inspector / シーンで差し替えられる
// スタンプの画像を入れなければ、赤い丸のスタンプをコードで作る
//==================================================
public class RESULT_SHEET : MonoBehaviour
{
    [Header("全体")]
    [SerializeField] private CanvasGroup m_group;
    [SerializeField] private RectTransform m_paper;
    [SerializeField] private Image m_colorStrip;

    [Header("4項目（行ごとに順番に出す）")]
    [SerializeField] private CanvasGroup[] m_rows = new CanvasGroup[4];
    [SerializeField] private Text m_nameText;
    [SerializeField] private Text m_rankText;
    [SerializeField] private Text m_starText;
    [SerializeField] private Text m_dataText;

    [Header("スタンプ")]
    [SerializeField] private RectTransform m_stamp;
    [SerializeField] private Image m_stampImage;
    [SerializeField] private Text m_stampText;
    [Tooltip("順位ごとの文言（1位, 2位, 3位, 4位）。仮。文言は別途決定")]
    [SerializeField] private string[] m_stampWords = { "大変\nよくできました", "よく\nできました", "がんばり\nました", "次に\n期待" };
    [SerializeField] private Color m_stampColor = new Color(0.85f, 0.12f, 0.12f, 0.9f);

    [Header("次へ")]
    [SerializeField] private Text m_nextText;

    [Header("文言")]
    [Tooltip("プレイヤー名（1P ～ 4P）。仮。プレイヤーカラーにちなんだ名前にする予定")]
    [SerializeField] private string[] m_playerNames = { "プレイヤー1", "プレイヤー2", "プレイヤー3", "プレイヤー4" };
    [SerializeField] private string m_rankFormat = "{0}位";

    [SerializeField] private Color[] m_playerColors =
    {
        new Color(1f, 0.35f, 0.35f),
        new Color(0.35f, 0.6f, 1f),
        new Color(0.4f, 0.9f, 0.45f),
        new Color(1f, 0.85f, 0.25f)
    };

    [Header("時間（秒）")]
    [SerializeField] private float m_paperTime = 0.5f;
    [SerializeField] private float m_rowInterval = 0.6f;
    [SerializeField] private float m_rowTime = 0.3f;
    [SerializeField] private float m_beforeStamp = 0.6f;

    [Header("音（任意）")]
    [SerializeField] private AudioSource m_audioSource;
    [SerializeField] private AudioClip m_rowSe;
    [SerializeField] private AudioClip m_stampSe;

    private int m_rank;

    //==================================================

    public void Hide()
    {
        if (m_group != null)
        {
            m_group.alpha = 0f;
            m_group.gameObject.SetActive(false);
        }

        ShowNextHint(false);
    }

    // 中身を入れて表示する（まだ項目・スタンプは出さない）
    public void Show(int playerNumber, int rank, int stars, int data)
    {
        m_rank = rank;

        int index = Mathf.Clamp(playerNumber - 1, 0, 3);

        SetText(m_nameText, index < m_playerNames.Length ? m_playerNames[index] : "プレイヤー" + playerNumber);
        SetText(m_rankText, rank > 0 ? string.Format(m_rankFormat, rank) : "－");
        SetText(m_starText, "× " + stars);
        SetText(m_dataText, "× " + data);

        if (m_colorStrip != null && index < m_playerColors.Length) m_colorStrip.color = m_playerColors[index];

        if (m_group != null)
        {
            m_group.gameObject.SetActive(true);
            m_group.alpha = 1f;
        }

        foreach (CanvasGroup row in m_rows)
        {
            if (row != null) row.alpha = 0f;
        }

        SetupStamp();
        ShowNextHint(false);
    }

    // シート → 4項目 → スタンプ
    public IEnumerator Play()
    {
        // シートが下から少し上がってくる
        if (m_paper != null)
        {
            Vector2 end = m_paper.anchoredPosition;
            Vector2 start = end + new Vector2(0f, -60f);

            for (float t = 0f; t < m_paperTime; t += Time.deltaTime)
            {
                m_paper.anchoredPosition = Vector2.Lerp(start, end, EaseOut(t / m_paperTime));
                yield return null;
            }

            m_paper.anchoredPosition = end;
        }

        // 4項目を順番に
        foreach (CanvasGroup row in m_rows)
        {
            if (row == null) continue;

            yield return new WaitForSeconds(m_rowInterval);

            PlaySe(m_rowSe);
            yield return ShowRow(row);
        }

        yield return new WaitForSeconds(m_beforeStamp);

        // ③ スタンプ
        yield return PressStamp();
    }

    public void ShowNextHint(bool isVisible)
    {
        if (m_nextText != null) m_nextText.gameObject.SetActive(isVisible);
    }

    void Update()
    {
        // 「次へ」をゆっくり点滅
        if (m_nextText != null && m_nextText.gameObject.activeSelf)
        {
            Color c = m_nextText.color;
            c.a = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.time * 2.5f));
            m_nextText.color = c;
        }
    }

    IEnumerator ShowRow(CanvasGroup row)
    {
        RectTransform rect = (RectTransform)row.transform;
        Vector2 end = rect.anchoredPosition;
        Vector2 start = end + new Vector2(-40f, 0f);

        for (float t = 0f; t < m_rowTime; t += Time.deltaTime)
        {
            float k = EaseOut(t / m_rowTime);
            row.alpha = k;
            rect.anchoredPosition = Vector2.Lerp(start, end, k);
            yield return null;
        }

        row.alpha = 1f;
        rect.anchoredPosition = end;
    }

    //==================================================
    // スタンプ
    //==================================================

    void SetupStamp()
    {
        if (m_stamp == null) return;

        m_stamp.gameObject.SetActive(false);

        // 画像が入っていなければ、赤い丸のスタンプを作る
        if (m_stampImage != null && m_stampImage.sprite == null)
        {
            m_stampImage.sprite = CreateStampSprite();
        }

        if (m_stampImage != null) m_stampImage.color = m_stampColor;

        if (m_stampText != null)
        {
            int index = Mathf.Clamp(m_rank - 1, 0, m_stampWords.Length - 1);
            m_stampText.text = m_rank > 0 && m_stampWords.Length > 0 ? m_stampWords[index] : "確認済";
            m_stampText.color = m_stampColor;
        }
    }

    // 大きく出す → 少し縮んで「ドンッ」
    IEnumerator PressStamp()
    {
        if (m_stamp == null) yield break;

        m_stamp.gameObject.SetActive(true);

        Quaternion rotation = Quaternion.Euler(0f, 0f, -14f);
        m_stamp.localRotation = rotation;

        CanvasGroup stampGroup = m_stamp.GetComponent<CanvasGroup>();

        // 大きく、少し透明で現れる
        const float showTime = 0.35f;

        for (float t = 0f; t < showTime; t += Time.deltaTime)
        {
            float k = EaseOut(t / showTime);
            m_stamp.localScale = Vector3.one * Mathf.Lerp(3.2f, 2.4f, k);
            if (stampGroup != null) stampGroup.alpha = Mathf.Lerp(0f, 0.6f, k);
            yield return null;
        }

        yield return new WaitForSeconds(0.25f);

        // ドンッ（一気に縮む）
        const float pressTime = 0.1f;

        for (float t = 0f; t < pressTime; t += Time.deltaTime)
        {
            float k = t / pressTime;
            m_stamp.localScale = Vector3.one * Mathf.Lerp(2.4f, 0.9f, k * k);
            if (stampGroup != null) stampGroup.alpha = Mathf.Lerp(0.6f, 1f, k);
            yield return null;
        }

        if (stampGroup != null) stampGroup.alpha = 1f;

        PlaySe(m_stampSe);
        StartCoroutine(Impact());
        StartCoroutine(Shake(m_paper, 0.25f, 14f));

        // 少し戻る
        const float settleTime = 0.12f;

        for (float t = 0f; t < settleTime; t += Time.deltaTime)
        {
            m_stamp.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t / settleTime);
            yield return null;
        }

        m_stamp.localScale = Vector3.one;

        yield return new WaitForSeconds(0.4f);
    }

    // 衝撃線と小さな星を、スタンプのまわりに飛ばす
    IEnumerator Impact()
    {
        const int LINES = 12;
        const int STARS = 8;
        const float TIME = 0.45f;

        Transform parent = m_stamp.parent;
        Vector2 center = m_stamp.anchoredPosition;

        var parts = new (RectTransform rect, Graphic graphic, Vector2 dir, float speed, bool isLine)[LINES + STARS];

        for (int i = 0; i < LINES; i++)
        {
            float angle = (360f / LINES) * i + Random.Range(-8f, 8f);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            var go = new GameObject("ImpactLine", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.15f, 0.15f, 0.2f, 0.9f);
            image.raycastTarget = false;

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = m_stamp.anchorMin;
            rect.sizeDelta = new Vector2(6f, 46f);
            rect.anchoredPosition = center + dir * 140f;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);

            parts[i] = (rect, image, dir, 260f, true);
        }

        for (int i = 0; i < STARS; i++)
        {
            float angle = Random.Range(0f, 360f);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            var go = new GameObject("ImpactStar", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var star = go.AddComponent<Text>();
            star.font = m_stampText != null ? m_stampText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            star.text = "★";
            star.fontSize = Random.Range(22, 36);
            star.alignment = TextAnchor.MiddleCenter;
            star.color = new Color(1f, 0.8f, 0.2f, 1f);
            star.raycastTarget = false;

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = m_stamp.anchorMin;
            rect.sizeDelta = new Vector2(50f, 50f);
            rect.anchoredPosition = center + dir * 120f;

            parts[LINES + i] = (rect, star, dir, Random.Range(140f, 240f), false);
        }

        for (float t = 0f; t < TIME; t += Time.deltaTime)
        {
            float k = t / TIME;

            foreach (var part in parts)
            {
                part.rect.anchoredPosition += part.dir * part.speed * Time.deltaTime * (1f - k);
                Color c = part.graphic.color;
                c.a = 1f - k;
                part.graphic.color = c;

                if (!part.isLine) part.rect.localRotation = Quaternion.Euler(0f, 0f, k * 180f);
            }

            yield return null;
        }

        foreach (var part in parts) Destroy(part.rect.gameObject);
    }

    static IEnumerator Shake(RectTransform target, float time, float power)
    {
        if (target == null) yield break;

        Vector2 basePosition = target.anchoredPosition;

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = 1f - t / time;
            target.anchoredPosition = basePosition + Random.insideUnitCircle * power * k;
            yield return null;
        }

        target.anchoredPosition = basePosition;
    }

    // 赤い丸のスタンプ（二重の輪。少しかすれた感じ）
    static Sprite CreateStampSprite()
    {
        const int SIZE = 256;
        var texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        var pixels = new Color32[SIZE * SIZE];
        float center = (SIZE - 1) * 0.5f;

        for (int y = 0; y < SIZE; y++)
        {
            for (int x = 0; x < SIZE; x++)
            {
                float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;

                // 外の太い輪と、内側の細い輪
                float ring = Band(d, 0.86f, 0.98f) + Band(d, 0.76f, 0.80f);
                ring = Mathf.Clamp01(ring);

                // かすれ
                float noise = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.6f + Mathf.PerlinNoise(x * 0.4f, y * 0.4f) * 0.4f;
                float alpha = ring * Mathf.Clamp01((noise - 0.22f) * 2.2f);

                pixels[y * SIZE + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0, 0, SIZE, SIZE), new Vector2(0.5f, 0.5f), 100f);
    }

    // inner ～ outer の間で 1（ふちは少しぼかす）
    static float Band(float d, float inner, float outer)
    {
        const float SOFT = 0.012f;
        return Mathf.Clamp01((d - inner) / SOFT + 1f) * Mathf.Clamp01((outer - d) / SOFT + 1f) *
               (d >= inner - SOFT && d <= outer + SOFT ? 1f : 0f);
    }

    //==================================================

    static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    static void SetText(Text text, string value)
    {
        if (text != null) text.text = value;
    }

    void PlaySe(AudioClip clip)
    {
        if (m_audioSource != null && clip != null) m_audioSource.PlayOneShot(clip);
    }
}
