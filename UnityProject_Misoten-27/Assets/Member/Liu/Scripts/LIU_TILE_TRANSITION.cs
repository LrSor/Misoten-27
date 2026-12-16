using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LIU_TILE_TRANSITION : MonoBehaviour
{
    [Header("まちスク・タイル演出")]
    [Tooltip("画面が完全に隠れると小さく出現するロゴ")]
    [SerializeField] private Sprite m_logo;
    [Tooltip("縦のタイル数。横の枚数は画面の縦横比に合わせます。")]
    [SerializeField, Range(4, 12)] private int m_rows = 7;
    [SerializeField, Range(0.5f, 1.1f)] private float m_logoScale = 1f;
    [SerializeField, Min(0.1f)] private float m_coverSeconds = 0.43f;
    [SerializeField, Min(0.05f)] private float m_popSeconds = 0.16f;
    [SerializeField, Range(0.2f, 0.3f)] private float m_holdSeconds = 0.25f;
    [SerializeField, Min(0.1f)] private float m_revealSeconds = 0.43f;

    [Header("開始前画面・表彰台（任意）")]
    [Tooltip("シーンの読み込み直後に表示する 1 枚。クリックで次へ進みます。")]
    [SerializeField] private Sprite m_introArt;
    [SerializeField] private Canvas m_content;
    [Tooltip("空欄なら同じシーン内の Content を開きます。")]
    [SerializeField] private string m_introScene;

    private static LIU_TILE_TRANSITION g_active;
    private GameObject m_intro;
    private Canvas m_overlay;
    private LIU_TILE_GRID m_grid;
    private Image m_mark;
    private AsyncOperation m_load;
    private AsyncOperation m_preload;

    public static bool IsPlaying => g_active != null;

    private void Start()
    {
        if (m_introArt == null || m_content == null) return;

        // 既存の PLAY / RESULT 画面は、次の演出で全面を覆うまで入力も描画も停止。
        Canvas page = CreateCanvas("Liu Intro", 1);
        m_intro = page.gameObject;
        m_content.gameObject.SetActive(false);
        Image backdrop = CreateImage(page, "Continue", null);
        backdrop.color = new Color32(13, 43, 114, 255);
        backdrop.raycastTarget = true;
        Button button = backdrop.gameObject.AddComponent<Button>();
        button.targetGraphic = CreateImage(page, "Stage Art", m_introArt);
        ColorBlock colors = button.colors;
        colors.highlightedColor = colors.selectedColor = Color.white;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(Continue);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        if (!string.IsNullOrWhiteSpace(m_introScene)) StartCoroutine(PreloadScene());
    }

    private IEnumerator PreloadScene()
    {
        // 前の演出が終わって開始前画面が見えたら、フィールドの先読みを始める。
        while (IsPlaying) yield return null;
        yield return null;
        if (!IsPlaying && m_intro != null) m_preload = PrepareScene(m_introScene);
    }

    public void Continue()
    {
        if (m_intro == null || IsPlaying) return;
        if (!string.IsNullOrWhiteSpace(m_introScene))
        {
            LoadScene(m_introScene);
            return;
        }
        PlayPage(() =>
        {
            m_content.gameObject.SetActive(true);
            Destroy(m_intro);
            m_intro = null;
        });
    }

    private static AsyncOperation PrepareScene(string sceneName)
    {
        // ビルドでは選択中のプロファイルを使用。エディターは Liu 内の未登録シーンも試せる。
        AsyncOperation operation = null;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
            operation = SceneManager.LoadSceneAsync(sceneName);
#if UNITY_EDITOR
        else if (System.IO.Path.GetFileName(sceneName) == sceneName)
        {
            string path = $"Assets/Member/Liu/Scene/{sceneName}.unity";
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path) != null)
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    path, new LoadSceneParameters(LoadSceneMode.Single));
        }
#endif
        if (operation != null) operation.allowSceneActivation = false;
        return operation;
    }

    public void LoadScene(string sceneName)
    {
        if (!isActiveAndEnabled || IsPlaying || string.IsNullOrWhiteSpace(sceneName)) return;
        if (m_intro != null && sceneName != m_introScene) return;
        m_load = m_preload ?? PrepareScene(sceneName);
        m_preload = null;
        if (m_load == null)
        {
            Debug.LogError($"[Liu] シーンが見つかりません。LiuSceneTest の登録を確認してください。{sceneName}", this);
            return;
        }
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Play(null));
    }

    // シーンを読み込まず、タイルで隠れた瞬間に UI を差し替える場合にも使用可能。
    public void PlayPage(Action onCovered)
    {
        if (isActiveAndEnabled && !IsPlaying && m_preload == null && onCovered != null)
            StartCoroutine(Play(onCovered));
    }

    private IEnumerator Play(Action onCovered)
    {
        g_active = this;
        bool loadFlag = m_load != null;
        try
        {
            m_overlay = CreateCanvas("Liu Tile Transition", short.MaxValue);
            m_overlay.transform.SetParent(transform, false);
            Image blocker = CreateImage(m_overlay, "Input Blocker", null);
            blocker.raycastTarget = true;
            blocker.color = Color.clear;
            var grid = new GameObject("Panels", typeof(RectTransform), typeof(LIU_TILE_GRID));
            m_grid = grid.GetComponent<LIU_TILE_GRID>();
            Stretch(m_grid.rectTransform, m_overlay);
            m_grid.Initialize(m_rows, Time.frameCount);
            m_mark = CreateImage(m_overlay, "まちスク", m_logo);
            // 4:3 と 16:9 でロゴの高さを揃え、縦長では画面幅に収める。
            m_mark.rectTransform.anchorMin = new Vector2(0.105f, 0.28f);
            m_mark.rectTransform.anchorMax = new Vector2(0.895f, 0.72f);
            m_mark.enabled = false;

            float elapsed = 0f;
            float cover = Mathf.Max(0.1f, m_coverSeconds);
            while (elapsed < cover)
            {
                m_grid.Draw(elapsed / cover, false);
                yield return null;
                elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
            m_grid.Draw(1f, false);
            SetLogo(0.48f, 1f);
            yield return null;

            elapsed = 0f;
            float pop = Mathf.Max(0.05f, m_popSeconds);
            while (elapsed < pop)
            {
                float t = elapsed / pop - 1f;
                SetLogo(1f + 0.52f * t * t * (2.7f * t + 1.7f), 1f);
                yield return null;
                elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
            SetLogo(1f, 1f);
            // ロゴが静止する時間にシーンを切り替える。ロード中は画面を開かない。
            double endTime = Time.realtimeSinceStartupAsDouble + Mathf.Clamp(m_holdSeconds, 0.2f, 0.3f);
            yield return null;
            if (loadFlag) m_load.allowSceneActivation = true;
            else onCovered?.Invoke();
            while (Time.realtimeSinceStartupAsDouble < endTime || (loadFlag && !m_load.isDone))
                yield return null;
            yield return null;

            elapsed = 0f;
            float reveal = Mathf.Max(0.1f, m_revealSeconds);
            while (elapsed < reveal)
            {
                float progress = elapsed / reveal;
                float fade = Mathf.SmoothStep(0f, 1f, progress / 0.22f);
                SetLogo(1f - fade * 0.4f, 1f - fade);
                m_grid.Draw(progress, true);
                yield return null;
                elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            }
        }
        finally
        {
            ReleaseOverlay();
            if (loadFlag) Destroy(gameObject);
        }
    }

    private void SetLogo(float scale, float alpha)
    {
        m_mark.enabled = m_logo != null && alpha > 0f;
        m_mark.color = new Color(1f, 1f, 1f, alpha);
        m_mark.rectTransform.localScale = Vector3.one * (m_logoScale * scale);
    }

    private static Canvas CreateCanvas(string objectName, int order)
    {
        var root = new GameObject(objectName, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        return canvas;
    }

    private static Image CreateImage(Canvas canvas, string objectName, Sprite sprite)
    {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        Image image = obj.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        Stretch(image.rectTransform, canvas);
        return image;
    }

    private static void Stretch(RectTransform rect, Canvas canvas)
    {
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void ReleaseOverlay()
    {
        if (m_load != null && !m_load.isDone) m_load.allowSceneActivation = true;
        m_load = null;
        if (m_overlay != null) Destroy(m_overlay.gameObject);
        m_overlay = null;
        if (g_active == this) g_active = null;
    }

    private void OnDestroy()
    {
        ReleaseOverlay();
        if (m_preload != null) m_preload.allowSceneActivation = true;
        if (m_intro != null) Destroy(m_intro);
    }
}
