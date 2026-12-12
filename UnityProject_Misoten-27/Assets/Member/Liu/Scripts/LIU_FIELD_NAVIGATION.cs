using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera), typeof(CODEX_FIELD_INVENTORY))]
[DefaultExecutionOrder(80)]
public sealed class LIU_FIELD_NAVIGATION : MonoBehaviour
{
    [SerializeField] private LIU_NAVIGATION_CATALOG m_catalog;
    private const float QUEST_RANGE = 1.65f;
    private const float SEEN_ALPHA = 0.42f;
    private const float FADE_SECONDS = 0.4f;

    private sealed class RECEIVER_ICON
    {
        public Image m_image;
        public int m_generation;
        public int m_lastFrame;
        public float m_seenTime = -1f;
    }

    private readonly Dictionary<LIU_FIELD_RECEIVER, RECEIVER_ICON> m_icons = new Dictionary<LIU_FIELD_RECEIVER, RECEIVER_ICON>();
    private readonly List<LIU_FIELD_RECEIVER> m_expired = new List<LIU_FIELD_RECEIVER>();
    private readonly RaycastHit[] m_hits = new RaycastHit[24];
    private Camera m_camera;
    private Canvas m_canvas;
    private RectTransform m_viewport;
    private RectTransform m_arrow;
    private CODEX_FIELD_INVENTORY m_inventory;
    private LIU_FIRST_PERSON_VIEW m_firstPerson;
    private LIU_FIELD_QUEST_SITES m_sites;

    public Quest GuidedQuest { get; private set; }
    public RectTransform QuestIndicator { get; private set; }
    public int GetItemId(PartData part) => m_catalog != null ? m_catalog.FindItemId(part) : 0;
    public QuestData GetQuestData(int itemId) => m_catalog != null && itemId > 0 && itemId <= m_catalog.Count
        ? m_catalog.GetEntry(itemId).m_quest : null;

    private void Awake()
    {
        m_camera = GetComponent<Camera>();
        m_inventory = GetComponent<CODEX_FIELD_INVENTORY>();
        m_firstPerson = GetComponent<LIU_FIRST_PERSON_VIEW>();
        if (m_catalog == null) { enabled = false; return; }

        if (TryGetComponent<CODEX_FIELD_PLAYER>(out _))
        {
            foreach (LIU_FIELD_QUEST_SITES sites in FindObjectsByType<LIU_FIELD_QUEST_SITES>(FindObjectsSortMode.None))
                if (sites.gameObject.scene == gameObject.scene) { m_sites = sites; break; }
            if (m_sites == null)
            {
                GameObject stations = new GameObject("Field quest stations");
                SceneManager.MoveGameObjectToScene(stations, gameObject.scene);
                m_sites = stations.AddComponent<LIU_FIELD_QUEST_SITES>();
                m_sites.Build(m_catalog);
            }
        }
        CreateOverlay();
    }

    public bool TryGetNearbyQuest(out int itemId, out GroupType group, out Vector3 position)
    {
        Quest quest = FindQuest(0, QUEST_RANGE);
        itemId = quest == null ? 0 : GetItemId(quest.Data.recommendedPart);
        group = quest == null ? default : quest.Data.group;
        position = quest == null ? default : quest.transform.position;
        return itemId != 0;
    }

    public bool TryGetReceiverIcon(LIU_FIELD_RECEIVER receiver, out Image icon)
    {
        icon = receiver != null && m_icons.TryGetValue(receiver, out RECEIVER_ICON state) ? state.m_image : null;
        return icon != null;
    }

    private Quest FindQuest(int itemId, float range)
    {
        Quest nearest = null;
        float bestDistance = range * range;
        if (m_sites != null)
        {
            foreach (Quest quest in m_sites.Quests) Consider(quest);
        }
        else if (LiuQuestManager.Instance != null && LiuQuestManager.Instance.gameObject.scene == gameObject.scene)
        {
            foreach (Quest quest in LiuQuestManager.Instance.ActiveQuests) Consider(quest);
        }
        return nearest;

        void Consider(Quest quest)
        {
            if (quest == null || !quest.isActiveAndEnabled || quest.Data == null) return;
            int id = GetItemId(quest.Data.recommendedPart);
            if (id == 0 || (itemId != 0 && id != itemId)) return;
            if (quest.TryGetComponent(out LIU_QUEST_STATUS status) && status.IsAccepted) return;
            Vector3 offset = quest.transform.position - transform.position;
            float distance = offset.x * offset.x + offset.z * offset.z;
            if (distance > bestDistance) return;
            bestDistance = distance;
            nearest = quest;
        }
    }

    private void LateUpdate()
    {
        m_canvas.enabled = m_camera.isActiveAndEnabled && !LIU_SCENE_CONTROLLER.IsTransitioning;
        if (!m_canvas.enabled) return;
        Rect area = m_camera.rect;
        m_viewport.anchorMin = area.min;
        m_viewport.anchorMax = area.max;

        foreach (LIU_FIELD_RECEIVER receiver in LIU_FIELD_RECEIVER.ActiveReceivers)
        {
            if (receiver == null || receiver.gameObject.scene != gameObject.scene
                || (m_camera.cullingMask & (1 << receiver.gameObject.layer)) == 0) continue;
            int id = receiver.GetItemId(m_catalog);
            if (id > 0 && id <= m_catalog.Count) UpdateReceiver(receiver, id);
        }
        foreach (var pair in m_icons)
            if (pair.Value.m_lastFrame != Time.frameCount) m_expired.Add(pair.Key);
        foreach (LIU_FIELD_RECEIVER receiver in m_expired)
        {
            m_icons[receiver].m_image.enabled = false;
            Destroy(m_icons[receiver].m_image.gameObject);
            m_icons.Remove(receiver);
        }
        m_expired.Clear();

        int equippedId = m_inventory.FrontItemId;
        GuidedQuest = equippedId == 0 ? null : FindQuest(equippedId, float.PositiveInfinity);
        QuestIndicator.gameObject.SetActive(GuidedQuest != null);
        if (GuidedQuest != null) PointAtQuest(GuidedQuest.transform.position + Vector3.up * 1.25f);
    }

    private void UpdateReceiver(LIU_FIELD_RECEIVER receiver, int itemId)
    {
        if (!m_icons.TryGetValue(receiver, out RECEIVER_ICON state))
        {
            RectTransform rect = CreateRect("Receiver " + itemId, m_viewport, new Vector2(42f, 42f));
            rect.SetAsFirstSibling();
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            state = new RECEIVER_ICON { m_image = image };
            m_icons.Add(receiver, state);
        }
        state.m_lastFrame = Time.frameCount;
        if (state.m_generation != receiver.Generation)
        {
            state.m_seenTime = -1f;
            state.m_generation = receiver.Generation;
        }
        state.m_image.sprite = m_catalog.GetEntry(itemId).m_icon;
        Vector3 body = receiver.VisualCenter;
        Vector3 anchor = body + Vector3.up * 0.94f;
        Vector3 viewport = m_camera.WorldToViewportPoint(anchor);
        bool showFlag = InView(viewport) && ClearSight(anchor, receiver.transform);
        state.m_image.enabled = showFlag;
        if (!showFlag) return;
        Place(state.m_image.rectTransform, viewport);

        // An icon peeking over a wall does not reveal the receiver behind it.
        if (state.m_seenTime < 0f && InView(m_camera.WorldToViewportPoint(body)) && ClearSight(body, receiver.transform))
            state.m_seenTime = Time.unscaledTime;
        float fade = state.m_seenTime < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - state.m_seenTime) / FADE_SECONDS);
        state.m_image.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, SEEN_ALPHA, fade));
    }

    private bool InView(Vector3 viewport)
    {
        return viewport.z >= m_camera.nearClipPlane && viewport.z <= m_camera.farClipPlane &&
            viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
    }

    private bool ClearSight(Vector3 point, Transform receiver)
    {
        Vector3 offset = point - transform.position;
        float distance = offset.magnitude;
        if (distance < 0.001f) return true;
        int count = Physics.RaycastNonAlloc(transform.position, offset / distance, m_hits, distance,
            m_camera.cullingMask, QueryTriggerInteraction.Ignore);
        if (count == m_hits.Length) return false;
        Transform player = m_firstPerson != null ? m_firstPerson.ViewPlayer : transform;
        for (int index = 0; index < count; index++)
        {
            Transform hit = m_hits[index].collider.transform;
            if (!hit.IsChildOf(receiver) && (player == null || !hit.IsChildOf(player))) return false;
        }
        return true;
    }

    private void PointAtQuest(Vector3 target)
    {
        Vector3 viewport = m_camera.WorldToViewportPoint(target);
        Vector2 center = new Vector2(0.5f, 0.5f);
        // 上の時計と下の星・装備枠の外側に、方角マーカーの表示領域を取る。
        Vector2 inset = new Vector2(0.065f, 0.24f);
        bool fitsFlag = InView(viewport) && viewport.x >= inset.x && viewport.x <= 1f - inset.x
            && viewport.y >= inset.y && viewport.y <= 1f - inset.y;
        m_arrow.gameObject.SetActive(!fitsFlag);
        if (fitsFlag) { Place(QuestIndicator, viewport); return; }

        Vector2 direction;
        if (viewport.z > m_camera.nearClipPlane)
            direction = (Vector2)viewport - center;
        else
        {
            // Mirrored perspective coordinates are unusable behind the camera.
            Vector3 offset = target - transform.position;
            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            direction = new Vector2(Vector3.Dot(offset, right), -Mathf.Abs(Vector3.Dot(offset, forward)));
        }
        if (direction.sqrMagnitude < 0.00001f) direction = Vector2.down;
        Vector2 edge = center - inset;
        direction /= Mathf.Max(Mathf.Abs(direction.x) / edge.x, Mathf.Abs(direction.y) / edge.y);
        Place(QuestIndicator, center + direction);
        Vector2 screenDirection = Vector2.Scale(direction, m_viewport.rect.size);
        m_arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg - 90f);
    }

    private void CreateOverlay()
    {
        GameObject overlay = new GameObject("Field navigation", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
        m_canvas = overlay.GetComponent<Canvas>();
        m_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        m_canvas.targetDisplay = m_camera.targetDisplay;
        m_canvas.sortingOrder = -1;
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        m_viewport = CreateRect("Player view", overlay.transform, Vector2.zero);
        m_viewport.anchorMin = m_camera.rect.min;
        m_viewport.anchorMax = m_camera.rect.max;
        QuestIndicator = CreateRect("Equipped quest", m_viewport, new Vector2(40f, 40f));
        RectTransform badge = CreateRect("Badge", QuestIndicator, new Vector2(29f, 29f));
        badge.localRotation = Quaternion.Euler(0f, 0f, 45f);
        SetFill(badge, new Color(0.14f, 0.1f, 0.06f, 0.94f));
        RectTransform label = CreateRect("!", QuestIndicator, new Vector2(32f, 46f));
        TextMeshProUGUI symbol = label.gameObject.AddComponent<TextMeshProUGUI>();
        symbol.raycastTarget = false;
        symbol.text = "!";
        symbol.fontStyle = FontStyles.Bold;
        symbol.fontSize = 30f;
        symbol.alignment = TextAlignmentOptions.Center;
        Color gold = new Color(1f, 0.83f, 0.25f, 1f);
        symbol.color = gold;
        m_arrow = CreateRect("Bearing", QuestIndicator, Vector2.zero);
        for (int side = -1; side <= 1; side += 2)
        {
            RectTransform stroke = CreateRect("Chevron", m_arrow, new Vector2(4f, 12f));
            stroke.anchoredPosition = new Vector2(side * 3.5f, 25f);
            stroke.localRotation = Quaternion.Euler(0f, 0f, side * 40f);
            SetFill(stroke, gold);
        }
        QuestIndicator.gameObject.SetActive(false);
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
    {
        RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private static void SetFill(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static void Place(RectTransform rect, Vector2 point)
    {
        rect.anchorMin = point;
        rect.anchorMax = point;
        rect.anchoredPosition = Vector2.zero;
    }

    private void OnEnable() { if (m_canvas != null) m_canvas.enabled = true; }
    private void OnDisable() { if (m_canvas != null) m_canvas.enabled = false; }
    private void OnDestroy() { if (m_canvas != null) Destroy(m_canvas.gameObject); }
}
