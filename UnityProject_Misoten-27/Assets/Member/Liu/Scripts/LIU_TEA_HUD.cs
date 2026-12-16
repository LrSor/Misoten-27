using UnityEngine;
using UnityEngine.UI;

// 1600 × 900 の伝票と木札の位置に文字を重ねる。器、茶筅、盆、猫はシーンのメッシュ。
internal sealed class LIU_TEA_HUD
{
    private const float UNIT = 0.0026f;
    private const int STEPS = LIU_MATCHA_CHALLENGE.STEPS;
    private const int CUPS = LIU_MATCHA_CHALLENGE.CUPS;
    private static readonly Color INK = new Color32(49, 42, 34, 255);
    private static readonly Color PINE = new Color32(23, 73, 65, 255);
    private static readonly Color SEAL = new Color32(178, 56, 32, 255);
    private static readonly Color PAPER = new Color32(255, 247, 218, 255);
    private static readonly Color GOLD = new Color32(255, 212, 123, 255);
    private static readonly Color DANGER = new Color32(255, 109, 67, 255);
    private static readonly Color[] COLORS =
    {
        new Color32(107, 220, 225, 255), new Color32(169, 217, 86, 255), new Color32(255, 166, 60, 255)
    };
    private static readonly string[] ACTIONS = { "ゆっくり", "ふつう", "はやく" };
    private static readonly string[] KEYS = { "1", "SPACE", "2" };
    private static readonly int FILL = Shader.PropertyToID("_Fill");
    private static readonly int ACCENT = Shader.PropertyToID("_Accent");

    private readonly Camera m_view;
    private readonly Font m_font;
    private readonly RectTransform m_root;
    private readonly MaterialPropertyBlock m_properties = new MaterialPropertyBlock();
    private readonly MeshRenderer m_gauge;
    private readonly MeshRenderer[] m_buttons = new MeshRenderer[STEPS];
    private readonly Vector3[] m_heights = new Vector3[STEPS];
    private readonly Transform[] m_foam = new Transform[CUPS];
    private readonly GameObject[] m_cups = new GameObject[CUPS];
    private readonly Transform m_cat, m_clockHand;
    private readonly GameObject[] m_faces = new GameObject[3];
    private readonly Text m_recipe, m_order, m_timer, m_score, m_chain, m_best, m_armor, m_prompt;
    private readonly Text[] m_rows = new Text[STEPS];
    private readonly Text[] m_keys = new Text[STEPS];
    private readonly Text[] m_marks = new Text[STEPS];
    private readonly RectTransform[] m_captions = new RectTransform[STEPS];
    private readonly Image m_selection, m_timeBar;
    private readonly Text m_reward, m_amount;
    private readonly RectTransform m_result;
    private readonly Text m_headline, m_total, m_summary, m_record;
    private readonly Text[] m_stars = new Text[3];
    private int m_target;
    private int m_lastTime;
    private int m_lastScore;
    private int m_pattern;
    private float m_limit, m_time, m_burst, m_endTime;
    private bool m_serveFlag;

    public LIU_TEA_HUD(Transform stage, Camera view, Font font)
    {
        m_view = view;
        m_font = font;
        ResizeView();
        m_cat = stage.Find("Mame");
        m_clockHand = stage.Find("ClockHand");
        m_faces[0] = stage.Find("Eyes").gameObject;
        m_faces[1] = stage.Find("Smile").gameObject;
        m_faces[2] = stage.Find("Worry").gameObject;
        m_gauge = stage.Find("TeaGauge").GetComponent<MeshRenderer>();
        for (int i = 0; i < CUPS; i++)
        {
            m_cups[i] = stage.Find("Filled" + i).gameObject;
            m_foam[i] = stage.Find("Foam" + i);
        }

        m_root = new GameObject("茶房の文字", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))
            .GetComponent<RectTransform>();
        m_root.SetParent(stage, false);
        var canvas = m_root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = m_root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        Label("Name", 183, 52, 226, 49, PAPER, "抹茶日和");
        Label("Seal", 334, 51, 40, 27, PAPER, "茶");
        m_prompt = Label("Instruction", 800, 141, 392, 28, PAPER);
        m_timer = Label("Clock", 1414, 93, 201, 51, PAPER);
        m_timeBar = Bar("Seconds", 1374, 145, 250, 5, GOLD);
        m_timeBar.rectTransform.pivot = new Vector2(0f, 0.5f);
        Place(m_timeBar.rectTransform, 1249, 145);
        Label("Score heading", 1374, 176, 178, 22, GOLD, "スコア");
        m_score = Label("Points", 1374, 220, 290, 51, PAPER);
        m_chain = Label("Chain", 1373, 344, 386, 36, PAPER, "５杯でクリア", true);
        m_best = Label("Record", 1374, 306, 320, 23, PAPER, "", true);
        m_armor = Label("Armor", 1373, 379, 267, 21, PAPER, "アーマー装備中", true);

        m_order = Label("Number", 219, 386, 222, 19, SEAL);
        m_recipe = Label("Recipe", 219, 420, 282, 35, INK);
        m_selection = Bar("Selected", 219, 480, 274, 50, PAPER);
        for (int i = 0; i < STEPS; i++)
        {
            int y = 482 + 67 * i;
            m_marks[i] = Label("Check", 108, y, 45, 24, SEAL);
            m_rows[i] = Label("Step", 193, y, 142, 27, INK);
            m_keys[i] = Label("Key", 302, y, 101, 23, INK);
            m_buttons[i] = stage.Find("Key" + i).GetComponent<MeshRenderer>();
            m_heights[i] = m_buttons[i].transform.localPosition;
            var cap = m_captions[i] = Box("Input", m_root, 527 + 273 * i, 824, 249, 72);
            Label("Key", 730, 450, 90, i == 1 ? 19 : 30, INK, KEYS[i], false, cap);
            Label("Speed", 840, 450, 145, 28, INK, ACTIONS[i], false, cap);
        }
        m_reward = Label("Comment", 1062, 237, 248, 43, PAPER, "", true);
        m_amount = Label("Bonus", 1062, 277, 260, 31, GOLD, "", true);

        m_result = Box("Result", m_root, 800, 450, 1600, 900);
        Bar("Shade", 800, 450, 6000, 4800, new Color(0.05f, 0.05f, 0.035f, 0.56f), m_result);
        Bar("Shadow", 811, 464, 637, 628, new Color(0f, 0f, 0f, 0.36f), m_result);
        Bar("Slip", 800, 450, 638, 626, PAPER, m_result);
        Bar("Ink", 800, 150, 638, 26, PINE, m_result);
        Bar("Ink", 800, 746, 638, 8, PINE, m_result);
        for (int i = 0; i < 18; i++)
            Bar("Perforation", 544 + i * 30, 490, 17, 2, new Color32(170, 143, 102, 255), m_result);
        Label("Receipt", 800, 206, 482, 25, SEAL, "抹茶日和　／　本日の成績", false, m_result);
        m_headline = Label("Title", 800, 271, 542, 59, PINE, "", false, m_result);
        for (int i = 0; i < 3; i++)
            m_stars[i] = Label("Star", 695 + 105 * i, 356, 100, 82, GOLD, "★", false, m_result);
        m_total = Label("Total", 800, 441, 562, 56, INK, "", false, m_result);
        m_summary = Label("Summary", 800, 534, 584, 30, INK, "", false, m_result);
        m_record = Label("Record", 800, 584, 580, 27, SEAL, "", false, m_result);
        Bar("Retry", 800, 670, 498, 74, PINE, m_result);
        Label("Keys", 800, 670, 476, 30, PAPER, "R  /  SPACE　もう一度", false, m_result);
    }

    private void ResizeView()
    {
        m_view.orthographicSize = UNIT * Mathf.Max(450f, 800f / m_view.aspect);
    }

    public void ResetRound(float seconds, bool armorFlag, int best)
    {
        m_lastTime = m_lastScore = -1;
        m_limit = seconds;
        m_time = m_burst = m_endTime = 0f;
        m_chain.text = "５杯でクリア";
        m_best.text = best == 0 ? "" : $"ベスト　{best:N0}";
        m_armor.enabled = armorFlag;
        m_prompt.enabled = true;
        m_chain.rectTransform.localScale = Vector3.one;
        m_result.gameObject.SetActive(false);
        foreach (var cup in m_cups) cup.SetActive(false);
        foreach (var pattern in m_foam) pattern.gameObject.SetActive(false);
        m_amount.enabled = m_reward.enabled = false;
    }

    public void SetOrder(string name, LIU_MATCHA_CHALLENGE game)
    {
        m_recipe.text = name;
        m_order.text = $"ご注文　{game.Delivered + 1} / {CUPS}";
        for (int i = 0; i < STEPS; i++)
        {
            int speed = game.GetStepSpeed(i);
            m_keys[i].text = KEYS[speed];
            m_rows[i].text = ACTIONS[speed];
        }
    }

    private void Paint(MeshRenderer surface, Color color, float fill)
    {
        m_properties.SetColor(ACCENT, color);
        m_properties.SetFloat(FILL, fill);
        surface.SetPropertyBlock(m_properties);
    }

    public void FocusStep(int step, int speed)
    {
        m_target = speed;
        m_selection.enabled = step < STEPS;
        m_selection.color = Color.Lerp(COLORS[speed], PAPER, 0.27f);
        Place(m_selection.rectTransform, 219, 482 + 67 * step);
        for (int i = 0; i < STEPS; i++)
        {
            m_marks[i].text = i < step ? "済" : i == step ? "▶" : "";
            m_marks[i].color = i < step ? SEAL : INK;
            m_rows[i].color = m_keys[i].color = i < step ? new Color32(122, 123, 96, 255) : INK;
            Paint(m_buttons[i], COLORS[i], i == speed && step < STEPS ? 1f : 0f);
        }
    }
    public void Reward(int chain, int points, bool perfectFlag, bool serveFlag, float bonus, int recipe)
    {
        m_serveFlag = serveFlag;
        m_burst = serveFlag ? LIU_MATCHA_CHALLENGE.SERVE_SECONDS : 0.55f;
        m_pattern = recipe;
        if (serveFlag) m_foam[recipe].gameObject.SetActive(true);
        m_chain.text = chain > 1 ? $"{chain} コンボ" : "";
        m_reward.text = serveFlag ? "お待たせ！" : perfectFlag ? "極上！" : "いいね！";
        m_amount.text = bonus > 0f ? $"+{points}   +{bonus:0.#}秒" : $"+{points}";
    }

    public void BreakChain()
    {
        m_chain.text = "";
    }

    public void StampCup(int count)
    {
        m_cups[count - 1].SetActive(true);
        FocusStep(STEPS, m_target);
    }

    public void ShowResult(int stars, bool brokenFlag, int delivered, int points, int best, int longest, bool recordFlag, int timePoints)
    {
        m_headline.text = stars == 3 ? "茶筅の達人" : stars > 0 ? "完売御礼！" : brokenFlag ? "茶碗が割れた" : "時間切れ";
        m_total.text = $"{points:N0} 点";
        m_summary.text = $"お届け  {delivered} / 5 杯     最大 {longest} コンボ";
        string record = recordFlag ? "新記録！" : "ベスト";
        m_record.text = brokenFlag ? "高速は短く、ひびが出たら手を離そう"
            : stars == 0 ? "光るキーを長押しして切り替えよう" : $"時間 +{timePoints}点    {record}  {best:N0}点";
        for (int i = 0; i < m_stars.Length; i++)
            m_stars[i].color = i < stars ? new Color32(222, 136, 32, 255) : new Color32(219, 206, 172, 255);
        m_endTime = 0f;
    }

    public void Tick(LIU_MATCHA_CHALLENGE game, int input, bool dangerFlag, float crack, float dt)
    {
        ResizeView();
        m_time += dt;
        int tenths = Mathf.CeilToInt(game.NetworkRemainingSeconds * 10f);
        if (tenths != m_lastTime)
        {
            m_lastTime = tenths;
            m_timer.text = $"{tenths / 10}.{tenths % 10}秒";
            m_timer.color = tenths <= 50 ? DANGER : PAPER;
            float remaining = Mathf.Clamp01(tenths / (10f * m_limit));
            m_timeBar.rectTransform.sizeDelta = new Vector2(250f * remaining, 5f);
            m_clockHand.localRotation = Quaternion.Euler(0f, 360f * (1f - remaining), 0f);
            m_timeBar.color = tenths <= 50 ? DANGER : GOLD;
        }
        if (game.Points != m_lastScore)
        {
            m_lastScore = game.Points;
            m_score.text = game.Points.ToString("N0");
        }
        bool finishFlag = game.GetIsFinish();
        bool matchFlag = input == m_target;
        bool missFlag = input >= 0 && !matchFlag && !game.Serving;
        m_prompt.text = finishFlag ? "本日の営業終了" : dangerFlag ? "割れそう！ 手を離して" : game.Serving ? "一杯できあがり！"
            : !game.Running ? "SPACE 長押しでスタート" : missFlag ? "光るキーに切り替えて！"
            : matchFlag ? "そのままキープ！" : "光るキーを長押し";
        m_prompt.color = dangerFlag ? DANGER : missFlag ? GOLD : PAPER;
        Paint(m_gauge, dangerFlag ? DANGER : game.Serving || finishFlag ? GOLD : COLORS[m_target],
            dangerFlag ? crack : game.Progress);

        for (int i = 0; i < STEPS; i++)
        {
            float lift = input == i ? -14f : i == m_target && !game.Serving && !finishFlag ? 6f + 4f * Mathf.Sin(m_time * 5f) : 0f;
            m_buttons[i].transform.localPosition = m_heights[i] + Vector3.up * (UNIT * lift);
            Place(m_captions[i], 527 + 273 * i, 824f - lift * 0.438f);
        }

        bool worriedFlag = dangerFlag || finishFlag && !game.GetIsGameClear();
        int face = worriedFlag ? 2 : m_burst > 0f || finishFlag || m_time % 3.6f < 0.12f ? 1 : 0;
        float tilt = worriedFlag ? Mathf.Sin(m_time * 21f) * 4f : 2f * Mathf.Sin(m_time * 3f) + 7f * Mathf.Sin(m_burst * 6f);
        m_cat.rotation = Quaternion.AngleAxis(tilt, m_view.transform.forward);
        for (int i = 0; i < m_faces.Length; i++)
        {
            if (m_faces[i].activeSelf != (face == i)) m_faces[i].SetActive(face == i);
            if (face == i) m_faces[i].transform.rotation = m_cat.rotation;
        }
        UpdateEffects(dt);
        if (!finishFlag) return;
        m_endTime += dt;
        float delay = game.GetIsGameClear() ? 0.98f : 0.12f;
        if (m_endTime < delay) return;
        if (!m_result.gameObject.activeSelf)
        {
            m_prompt.enabled = false;
            m_result.gameObject.SetActive(true);
        }
        float elapsed = m_endTime - delay;
        Place(m_result, 800f, 450f + 70f * Mathf.Exp(-elapsed * 16f));
        for (int i = 0; i < m_stars.Length; i++)
        {
            float t = Mathf.Clamp01((elapsed - i * 0.1f) * 6f);
            m_stars[i].rectTransform.localScale = Vector3.one * (t + 0.45f * Mathf.Sin(t * Mathf.PI));
        }
    }

    public float GetWhiskLift()
    {
        float elapsed = LIU_MATCHA_CHALLENGE.SERVE_SECONDS - m_burst;
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed, m_burst) * 5f);
    }

    private void UpdateEffects(float dt)
    {
        if (m_burst <= 0f) return;
        m_burst = Mathf.Max(0f, m_burst - dt);
        float t = 1f - m_burst / (m_serveFlag ? LIU_MATCHA_CHALLENGE.SERVE_SECONDS : 0.55f);
        m_amount.enabled = m_reward.enabled = m_burst > 0f;
        if (m_serveFlag)
        {
            float lift = GetWhiskLift();
            var foam = m_foam[m_pattern];
            foam.localScale = Vector3.one * lift;
            foam.localRotation = Quaternion.Euler(0f, -20f * (1f - lift), 0f);
            if (m_burst <= 0f) foam.gameObject.SetActive(false);
        }
        float pop = Mathf.Min(1f, Mathf.Min(t * 7f, (1f - t) * 5f));
        m_reward.rectTransform.localScale = m_amount.rectTransform.localScale = Vector3.one * pop;
        Place(m_reward.rectTransform, 1080, 229 - t * 44);
        Place(m_amount.rectTransform, 1080, 273 - t * 44);
        m_chain.rectTransform.localScale = Vector3.one * (1f + 0.16f * Mathf.Sin(t * Mathf.PI));
    }

    private static void Place(RectTransform rect, float x, float y)
    {
        rect.anchoredPosition = new Vector2(x - 800f, 450f - y);
    }

    private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        Place(rect, x, y);
        return rect;
    }

    private Image Bar(string name, float x, float y, float w, float h, Color color, Transform parent = null)
    {
        var image = Box(name, parent ?? m_root, x, y, w, h).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private Text Label(string name, float x, float y, float width, int size, Color color,
        string value = "", bool outlineFlag = false, Transform parent = null)
    {
        var text = Box(name, parent ?? m_root, x, y, width, size * 1.65f).gameObject.AddComponent<Text>();
        text.font = m_font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.alignByGeometry = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.color = color;
        text.text = value;
        if (outlineFlag)
        {
            var edge = text.gameObject.AddComponent<Outline>();
            edge.effectColor = INK;
            edge.effectDistance = new Vector2(2.5f, -2.5f);
        }
        return text;
    }
}
