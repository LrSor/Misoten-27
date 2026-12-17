using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class JOYCON_TEST : MonoBehaviour
{
    [SerializeField] private InputActionAsset m_actions;
    [SerializeField] private Font m_font;
    [SerializeField] private Sprite m_circle;
    private Text m_status;
    private PANEL m_panel;
    private static readonly Color32 m_ink = new Color32(15, 23, 39, 255);
    private static readonly Color32 m_idle = new Color32(45, 60, 82, 255);
    private static readonly Color32 m_muted = new Color32(166, 183, 206, 255);

    private sealed class PANEL
    {
        public JoyconInputBridge m_bridge;
        public Joycon m_device;
        public Text m_state;
        public Text m_axis;
        public RectTransform m_stick;
        public Color m_accent;
        public UnityEngine.UI.Image[] m_buttons = new UnityEngine.UI.Image[12];
        public float[] m_lightUntil = new float[12];
    }

    private void Start()
    {
        var devices = JoyconManager.Instance.j;
        var root = transform;
        Label(root, "Joy-Con   /   横持ち入力テスト", -344, 293, 34, Color.white, 550);
        m_status = Label(root, "", 425, 293, 24, m_muted, 340);
        Box(root, "Separator", 0, 242, 1160, 2, m_idle);
        Label(root, "SL・SR を上にして操作してください     /     接続を変更したら再生し直してください", 0, -301, 21, m_muted, 1180);

        if (devices.Count == 0)
        {
            m_status.text = "未接続";
            Label(root, "Joy-Con を 1 本接続してください", 0, 28, 40, Color.white, 1100);
            Label(root, "Bluetooth 接続後、シーンを再生し直すと入力テストが始まります", 0, -44, 24, m_muted, 1160);
            return;
        }

        m_panel = CreatePanel(devices[0].isLeft);
        m_panel.m_device = devices[0];
        var player = new GameObject("Joy-Con");
        player.transform.SetParent(root, false);
        player.SetActive(false);
        var input = player.AddComponent<PlayerInput>();
        input.actions = m_actions;
        input.defaultControlScheme = "Joycon";
        input.neverAutoSwitchControlSchemes = true;
        m_panel.m_bridge = player.AddComponent<JoyconInputBridge>();
        m_panel.m_bridge.PrepareTestPad();
        player.SetActive(true);
    }

    private PANEL CreatePanel(bool useLeftFlag)
    {
        var panel = new PANEL();
        panel.m_accent = useLeftFlag ? new Color32(63, 222, 228, 255) : new Color32(255, 112, 103, 255);
        var card = Box(transform, "Joy-Con Panel", 0, -10, 960, 464, new Color32(25, 36, 55, 255)).rectTransform;
        Box(card, "Accent", 0, 230, 960, 4, panel.m_accent);
        Label(card, useLeftFlag ? "Joy-Con (L)" : "Joy-Con (R)", -333, 180, 32, panel.m_accent, 260);
        panel.m_state = Label(card, "Virtual Gamepad", 313, 180, 23, m_muted, 280);
        Label(card, "JoyconLib", -349, 112, 21, m_muted, 180);
        Label(card, "仮想パッド", -349, 58, 21, m_muted, 180);
        string[] shoulders = { "SL", "SR", useLeftFlag ? "L" : "R", useLeftFlag ? "ZL" : "ZR" };
        for (int i = 0; i < 8; i++)
        {
            string title = shoulders[i % 4];
            var button = Box(card, title, -170 + i % 4 * 174, i < 4 ? 58 : 112, 142, 38, m_idle);
            Label(button.transform, title, 0, 0, 22, Color.white, 100);
            panel.m_buttons[4 + i] = button;
        }
        var controls = Box(card, "Controls", 0, -55, 566, 300, Color.clear).rectTransform;
        controls.localScale = Vector3.one * 1.04f;
        card = controls;
        Box(card, "Stick range", -134, -23, 160, 160, m_idle, true);
        Box(card, "Stick well", -134, -23, 152, 152, m_ink, true);
        Box(card, "X", -134, -23, 148, 2, m_idle);
        Box(card, "Y", -134, -23, 2, 148, m_idle);
        panel.m_stick = Box(card, "Stick", -134, -23, 46, 46, panel.m_accent, true).rectTransform;
        panel.m_axis = Label(card, "", -134, -145, 18, m_muted, 278);
        Label(card, "N  /  E  /  S  /  W", 131, -145, 18, m_muted, 250);
        string[] names = useLeftFlag ? new[] { "→", "↓", "←", "↑" } : new[] { "Y", "X", "A", "B" };
        int[] xs = { 131, 200, 131, 62 };
        int[] ys = { 46, -23, -92, -23 };
        for (int i = 0; i < names.Length; i++)
        {
            var button = Box(card, names[i], xs[i], ys[i], 66, 66, m_idle, true);
            Label(button.transform, names[i], 0, 0, 28, Color.white, 66);
            panel.m_buttons[i] = button;
        }
        return panel;
    }

    private void LateUpdate()
    {
        if (m_panel == null) return;
        var pad = m_panel.m_bridge.Source != null ? m_panel.m_bridge.VirtualPad : null;
        m_status.text = pad == null ? "未接続" : "接続中";
        m_status.color = pad == null ? m_muted : m_panel.m_accent;
        Refresh(m_panel, pad);
    }

    private static void Refresh(PANEL panel, Gamepad pad)
    {
        panel.m_state.text = pad == null ? "Virtual Gamepad" : $"Virtual Gamepad   #{pad.deviceId}";
        Vector2 axis = pad == null ? Vector2.zero : pad.leftStick.ReadValue();
        panel.m_stick.anchoredPosition = new Vector2(-134, -23) + axis * 53;
        panel.m_axis.text = pad == null ? "X  --       Y  --" : $"X  {axis.x:F2}      Y  {axis.y:F2}";
        var source = panel.m_device.state >= Joycon.state_.ATTACHED ? panel.m_device : null;
        SetButton(0, pad != null && pad.buttonNorth.isPressed);
        SetButton(1, pad != null && pad.buttonEast.isPressed);
        SetButton(2, pad != null && pad.buttonSouth.isPressed);
        SetButton(3, pad != null && pad.buttonWest.isPressed);
        SetButton(4, pad != null && (pad.leftShoulder.isPressed || pad.leftShoulder.wasPressedThisFrame));
        SetButton(5, pad != null && (pad.rightShoulder.isPressed || pad.rightShoulder.wasPressedThisFrame));
        SetButton(6, pad != null && (pad.leftTrigger.isPressed || pad.leftTrigger.wasPressedThisFrame));
        SetButton(7, pad != null && (pad.rightTrigger.isPressed || pad.rightTrigger.wasPressedThisFrame));
        SetButton(8, source != null && source.GetButton(Joycon.Button.SL));
        SetButton(9, source != null && source.GetButton(Joycon.Button.SR));
        SetButton(10, source != null && source.GetButton(Joycon.Button.SHOULDER_1));
        SetButton(11, source != null && source.GetButton(Joycon.Button.SHOULDER_2));

        void SetButton(int index, bool pressFlag)
        {
            // 短い押下でも確認できるように、表示だけを延長する。
            if (pressFlag) panel.m_lightUntil[index] = Time.unscaledTime + 0.18f;
            if (source == null) panel.m_lightUntil[index] = 0f;
            pressFlag = Time.unscaledTime < panel.m_lightUntil[index];
            var button = panel.m_buttons[index];
            button.color = pressFlag ? panel.m_accent : m_idle;
            button.rectTransform.localScale = Vector3.one * (pressFlag ? 1.12f : 1f);
            button.transform.GetChild(0).GetComponent<Text>().color = pressFlag ? m_ink : Color.white;
        }
    }

    private UnityEngine.UI.Image Box(Transform parent, string title, float x, float y, float width, float height, Color color, bool roundFlag = false)
    {
        var image = Create<UnityEngine.UI.Image>(parent, title, x, y, width, height, color);
        if (roundFlag) image.sprite = m_circle;
        return image;
    }

    private Text Label(Transform parent, string title, float x, float y, int size, Color color, float width)
    {
        var label = Create<Text>(parent, "Label", x, y, width, size * 1.6f, color);
        label.font = m_font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.text = title;
        return label;
    }

    private static T Create<T>(Transform parent, string title, float x, float y, float width, float height, Color color) where T : Graphic
    {
        var item = new GameObject(title, typeof(RectTransform)).AddComponent<T>();
        var rect = item.rectTransform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        item.color = color;
        item.raycastTarget = false;
        return item;
    }
}
