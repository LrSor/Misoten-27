using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class LiuPartPickupController : MonoBehaviour
{
    [Header("取得テスト設定")]
    [SerializeField] private bool m_pickupFlag = true;
    [SerializeField] private Key m_pickupKey = Key.F;

    [Tooltip("キーボードで操作するテスト用プレイヤー")]
    [SerializeField]
    private string m_keyboardPlayerName = "Player_1";

    [Header("取得案内")]
    [SerializeField] private TMP_Text m_pickupText;

    [Tooltip("HUD の２枠に取得データを保存する")]
    [SerializeField] private bool m_storePartsFlag;

    public PartData FrontPart { get; private set; }
    public PartData BackPart { get; private set; }
    private GameObject m_inventoryPlayer;

    private void Awake()
    {
        // 開始時は取得案内を非表示にする。
        UpdatePickupText(null);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        PlayerSpawnManager playerManager = PlayerSpawnManager.Instance;
        LiuPartManager partManager = LiuPartManager.Instance;

        if (!m_pickupFlag
            || m_pickupKey == Key.None
            || (keyboard == null && !m_storePartsFlag)
            || playerManager == null
            || partManager == null
            || LIU_SCENE_CONTROLLER.IsTransitioning)
        {
            UpdatePickupText(null);
            return;
        }

        // キーボードを担当するプレイヤーを探す。
        GameObject player = null;

        foreach (GameObject candidate in playerManager.SpawnedPlayers)
        {
            if (candidate != null
                && candidate.activeInHierarchy
                && candidate.name == m_keyboardPlayerName)
            {
                player = candidate;
                break;
            }
        }

        if (player == null)
        {
            UpdatePickupText(null);
            return;
        }

        if (m_storePartsFlag)
            UpdateInventoryPlayer(player, keyboard);

        Part nearestPart = null;
        float nearestDistance = float.MaxValue;

        // 検知範囲内にある運動データの中から、最も近いものを選ぶ。
        foreach (Part part in partManager.ActiveParts)
        {
            if (part == null
                || part.Data == null
                || !part.gameObject.activeInHierarchy)
            {
                continue;
            }

            LiuPartProximity area = part.GetComponent<LiuPartProximity>();

            if (area == null || !area.IsPlayerInRange(player))
            {
                continue;
            }

            float distance =
                (part.transform.position - player.transform.position)
                .sqrMagnitude;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestPart = part;
            }
        }

        // 表示対象と取得対象を同じ運動データにする。
        UpdatePickupText(nearestPart);

        if (nearestPart == null
            || keyboard == null || !keyboard[m_pickupKey].wasPressedThisFrame)
        {
            return;
        }

        // 空いている枠から詰める。両方にデータがあれば、手前の枠を入れ替える。
        if (m_storePartsFlag)
        {
            if (FrontPart == null || BackPart != null)
                FrontPart = nearestPart.Data;
            else
                BackPart = nearestPart.Data;
        }
        Debug.Log(
            $"[LiuPartPickupController] {player.name} が "
            + $"「{nearestPart.Data.partName}」をテスト取得しました。");

        UpdatePickupText(null);

        // 既存の取得イベントを通して、同じ種類を別地点に再生成する。
        nearestPart.PickUp();
    }

    private void UpdateInventoryPlayer(GameObject player, Keyboard keyboard)
    {
        if (m_inventoryPlayer != player)
        {
            m_inventoryPlayer = player;
            FrontPart = null;
            BackPart = null;
        }

        Gamepad pad = Gamepad.current;
        bool switchFlag = keyboard != null && keyboard.tabKey.wasPressedThisFrame;
        if (pad != null)
        {
            // A の物理位置は Xbox 配列と Nintendo 配列で異なる。
            var button = pad.buttonEast.shortDisplayName == "A" ? pad.buttonEast : pad.buttonSouth;
            switchFlag |= button.wasPressedThisFrame;
        }
        if (switchFlag)
            (FrontPart, BackPart) = (BackPart, FrontPart);
    }

    private void UpdatePickupText(Part part)
    {
        if (m_pickupText == null)
        {
            return;
        }

        bool shouldShow = part != null && part.Data != null;

        string action = FrontPart != null && BackPart != null ? "手前と交換" : "取得";
        string message = shouldShow
            ? $"{m_pickupKey}：{action}　{part.Data.partName}"
            : string.Empty;

        // 内容が変わったときだけ文字を更新する。
        if (m_pickupText.text != message)
        {
            m_pickupText.text = message;
        }

        if (m_pickupText.gameObject.activeSelf != shouldShow)
        {
            m_pickupText.gameObject.SetActive(shouldShow);
        }
    }

    private void OnDisable()
    {
        // コントローラー停止時に案内を残さない。
        UpdatePickupText(null);
    }
}
