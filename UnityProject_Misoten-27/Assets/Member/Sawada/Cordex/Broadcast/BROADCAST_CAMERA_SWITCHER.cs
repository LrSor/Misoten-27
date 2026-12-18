using Klak.Spout;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpoutSender))]
public sealed class BROADCAST_CAMERA_SWITCHER : MonoBehaviour
{
    [System.Serializable]
    private struct CHANNEL
    {
        public Camera m_camera;
        public Button m_button;
    }

    [SerializeField] private CHANNEL[] m_channels;
    private SpoutSender m_sender;

    private void Awake()
    {
        m_sender = GetComponent<SpoutSender>();
        m_sender.captureMethod = CaptureMethod.Camera;
        SelectCamera(1);
    }

    // Canvas buttons pass their one-based camera number.
    public void SelectCamera(int number)
    {
        if (number < 1 || number > m_channels.Length) return;

        Camera target = m_channels[number - 1].m_camera;
        if (target == null || !target.gameObject.activeInHierarchy) return;

        foreach (var channel in m_channels)
        {
            Camera camera = channel.m_camera;
            bool selectFlag = camera == target;
            if (camera != null)
            {
                camera.enabled = selectFlag;
                if (camera.TryGetComponent(out AudioListener listener))
                    listener.enabled = selectFlag;
            }
            if (channel.m_button != null)
                channel.m_button.interactable = !selectFlag;
        }

        m_sender.sourceCamera = target;
    }
}
