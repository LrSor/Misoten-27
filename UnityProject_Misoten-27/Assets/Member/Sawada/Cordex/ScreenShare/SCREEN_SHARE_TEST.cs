using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace Sawada.Cordex.ScreenShare
{
    [DisallowMultipleComponent]
    public sealed class SCREEN_SHARE_TEST : MonoBehaviour
    {
        [SerializeField, Range(1024, 65535)] private int m_port = 8091;
        [SerializeField, Range(1, 20)] private int m_frameRate = 10;
        [SerializeField, Range(320, 1920)] private int m_maxWidth = 960;
        [SerializeField, Range(30, 95)] private int m_jpegQuality = 75;
        [SerializeField] private Shader m_cubeShader;
        private SCREEN_SHARE_SERVER m_server;
        private readonly List<string> m_addresses = new List<string>();
        private int m_addressIndex;
        private Transform m_cube;
        private Material m_cubeMaterial;
        private Material m_floorMaterial;
        private Texture2D m_qr;
        private RenderTexture m_screenTexture;
        private RenderTexture m_scaledTexture;
        private Texture2D m_readback;
        private GUIStyle m_titleStyle, m_textStyle, m_smallStyle, m_buttonStyle;
        private string m_url = "", m_status = "Starting...";
        private bool m_backgroundFlag;
        private float m_began, m_nextFrame;
        private long m_frames;
        private int m_frameBytes;

        private void Awake()
        {
            m_began = Time.realtimeSinceStartup;
            CreateWorld();
        }

        private void OnEnable()
        {
            m_backgroundFlag = Application.runInBackground;
            Application.runInBackground = true;
            FindAddresses();
            StartSharing();
            StartCoroutine(CaptureFrames());
        }

        private void CreateWorld()
        {
            if (m_cubeShader == null)
            {
                m_status = "Cube shader reference is missing.";
                Debug.LogError("[ScreenShare] Cube shader reference is missing.", this);
                return;
            }
            var cameraObject = new GameObject("Test Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.3f, -10f);
            cameraObject.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -1.3f, 10f));
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.065f, 0.12f);
            camera.orthographic = true;
            camera.orthographicSize = 4f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 50f;
            camera.allowHDR = false;
            camera.allowMSAA = false;

            m_cubeMaterial = new Material(m_cubeShader) { name = "ScreenShare Cube (runtime)" };
            m_cubeMaterial.color = new Color(1f, 0.48f, 0.12f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Moving Cube";
            cube.transform.SetParent(transform, false);
            cube.transform.localScale = Vector3.one * 1.7f;
            cube.GetComponent<Renderer>().sharedMaterial = m_cubeMaterial;
            m_cube = cube.transform;

            m_floorMaterial = new Material(m_cubeShader) { name = "ScreenShare Floor (runtime)" };
            m_floorMaterial.color = new Color(0.1f, 0.17f, 0.25f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Test Floor";
            floor.transform.SetParent(transform, false);
            floor.transform.localPosition = new Vector3(0f, -1.7f, 2f);
            floor.transform.localScale = new Vector3(16f, 0.15f, 9f);
            floor.GetComponent<Renderer>().sharedMaterial = m_floorMaterial;
        }

        private void FindAddresses()
        {
            m_addresses.Clear();
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up ||
                        adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var properties = adapter.GetIPProperties();
                    foreach (var unicast in properties.UnicastAddresses)
                    {
                        var address = unicast.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] bytes = address.GetAddressBytes();
                        if (bytes[0] == 0 || bytes[0] == 127 || bytes[0] >= 224) continue;
                        string text = address.ToString();
                        if (m_addresses.Contains(text)) continue;
                        if (properties.GatewayAddresses.Count > 0 && bytes[0] != 169) m_addresses.Insert(0, text);
                        else m_addresses.Add(text);
                    }
                }
            }
            catch (NetworkInformationException exception) { Debug.LogWarning("[ScreenShare] " + exception.Message); }
            if (m_addresses.Count == 0) m_addresses.Add("127.0.0.1");
            m_addressIndex = 0;
        }

        private void StartSharing()
        {
            if (m_server != null) return;
            try
            {
                m_server = new SCREEN_SHARE_SERVER(Mathf.Clamp(m_port, 1024, 65535));
                RefreshQr();
                m_nextFrame = 0f;
                m_status = "Sharing / same Wi-Fi required";
                Debug.Log("[ScreenShare] Open on your phone: " + m_url, this);
            }
            catch (Exception exception)
            {
                StopSharing();
                m_status = "Cannot start: " + exception.Message;
                Debug.LogError("[ScreenShare] " + m_status, this);
            }
        }

        private void RefreshQr()
        {
            m_url = m_server.GetUrl(m_addresses[m_addressIndex]);
            bool[,] modules = SCREEN_SHARE_QR.Encode(m_url);
            const int BORDER = 4;
            int size = SCREEN_SHARE_QR.SIZE + BORDER * 2;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int column = x - BORDER, row = y - BORDER;
                    bool darkFlag = column >= 0 && column < SCREEN_SHARE_QR.SIZE &&
                        row >= 0 && row < SCREEN_SHARE_QR.SIZE && modules[column, row];
                    // Texture rows start at the bottom; the QR grid starts at the top.
                    pixels[(size - 1 - y) * size + x] = darkFlag
                        ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
                }
            if (m_qr != null) Destroy(m_qr);
            m_qr = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { name = "Viewer QR (runtime)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            m_qr.SetPixels32(pixels);
            m_qr.Apply(false, true);
        }

        private void Update()
        {
            if (m_cube == null) return;
            float elapsed = Time.realtimeSinceStartup - m_began;
            m_cube.localPosition = new Vector3(2.25f + Mathf.Sin(elapsed * 0.9f) * 0.7f,
                Mathf.Sin(elapsed * 1.7f) * 0.35f, 0f);
            m_cube.localRotation = Quaternion.Euler(elapsed * 29f, elapsed * 53f, elapsed * 17f);
        }

        private IEnumerator CaptureFrames()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                if (m_server == null || Time.realtimeSinceStartup < m_nextFrame || Screen.width < 1 || Screen.height < 1) continue;
                m_nextFrame = Time.realtimeSinceStartup + 1f / Mathf.Clamp(m_frameRate, 1, 20);
                // Catch outside the iterator's yield: a failed capture leaves a useful PC error.
                try { CaptureFrame(); }
                catch (Exception exception)
                {
                    StopSharing();
                    m_status = "Capture failed: " + exception.Message;
                    Debug.LogError("[ScreenShare] " + m_status, this);
                }
            }
        }

        private void CaptureFrame()
        {
            int width = Mathf.Min(Screen.width, Mathf.Clamp(m_maxWidth, 320, 1920));
            int height = Mathf.Max(1, Mathf.RoundToInt((float)Screen.height * width / Screen.width));
            if (m_screenTexture == null || m_readback == null || m_screenTexture.width != Screen.width || m_screenTexture.height != Screen.height ||
                m_readback.width != width || m_readback.height != height)
            {
                ReleaseCapture();
                m_screenTexture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                m_screenTexture.Create();
                m_scaledTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                m_scaledTexture.Create();
                m_readback = new Texture2D(width, height, TextureFormat.RGB24, false);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(m_screenTexture);
            // D3D/Metal screenshot targets start at the top; ReadPixels reads from the bottom.
            // Normalize before JPEG encoding so text and the QR stay upright on the phone.
            if (SystemInfo.graphicsUVStartsAtTop)
                Graphics.Blit(m_screenTexture, m_scaledTexture, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(m_screenTexture, m_scaledTexture);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = m_scaledTexture;
                m_readback.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                m_readback.Apply(false, false);
            }
            finally { RenderTexture.active = previous; }
            byte[] frame = m_readback.EncodeToJPG(Mathf.Clamp(m_jpegQuality, 30, 95));
            m_server.Publish(frame);
            m_frames++;
            m_frameBytes = frame.Length;
        }

        private void OnGUI()
        {
            if (m_titleStyle == null)
            {
                m_titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 25, fontStyle = FontStyle.Bold };
                m_textStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
                m_smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
                m_buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16 };
            }
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280f * scale) * 0.5f,
                (Screen.height - 720f * scale) * 0.5f), Quaternion.identity, Vector3.one * scale);
            GUI.Box(new Rect(20, 20, 410, 680), GUIContent.none);
            GUI.Label(new Rect(42, 35, 375, 40), "PHONE VIEW / CUBE TEST", m_titleStyle);
            GUI.Label(new Rect(42, 80, 365, 55), "1. Connect to the same Wi-Fi.\n2. Scan this QR with your phone.", m_textStyle);
            if (m_qr != null) GUI.DrawTexture(new Rect(95, 145, 246, 246), m_qr, ScaleMode.StretchToFill, false);
            GUI.Label(new Rect(42, 402, 365, 55), m_status, m_textStyle);
            // Selectable for copying; user edits are deliberately not retained.
            GUI.TextArea(new Rect(42, 466, 365, 65), m_url);
            if (GUI.Button(new Rect(42, 544, 175, 38), m_server == null ? "Start sharing" : "Stop sharing", m_buttonStyle))
            { if (m_server == null) { FindAddresses(); StartSharing(); } else StopSharing(); }
            GUI.enabled = m_server != null && m_addresses.Count > 1;
            if (GUI.Button(new Rect(230, 544, 177, 38), "Next PC address", m_buttonStyle))
            { m_addressIndex = (m_addressIndex + 1) % m_addresses.Count; RefreshQr(); }
            GUI.enabled = true;
            GUI.Label(new Rect(42, 593, 365, 95), "If it will not connect: allow Unity on your private network; try Next PC address.\nKeep the Unity Game tab visible.\n" +
                (m_addresses.Count > 0 && m_addresses[m_addressIndex] == "127.0.0.1" ? "No LAN IPv4 found: PC-only URL." : "Video only / no sound or controls."), m_smallStyle);
            GUI.Label(new Rect(560, 35, 660, 45), "PC GAME SCREEN", m_titleStyle);
            GUI.Label(new Rect(560, 590, 660, 90), "Elapsed: " + (Time.realtimeSinceStartup - m_began).ToString("F1") + " s\n" +
                "Captured: " + m_frames + " / JPEG: " + (m_frameBytes / 1024) + " KB / Requests: " +
                (m_server == null ? 0 : m_server.FrameRequests) + "\nWatch the cube and this timer on your phone.", m_textStyle);
            GUI.matrix = previous;
        }

        private void StopSharing()
        {
            m_server?.Dispose();
            m_server = null;
            if (m_qr != null) Destroy(m_qr);
            m_qr = null;
            m_url = "";
            m_status = "Stopped. Start sharing to get a new QR.";
        }

        private void ReleaseCapture()
        {
            if (m_screenTexture != null) { m_screenTexture.Release(); Destroy(m_screenTexture); }
            if (m_scaledTexture != null) { m_scaledTexture.Release(); Destroy(m_scaledTexture); }
            if (m_readback != null) Destroy(m_readback);
            m_screenTexture = null;
            m_scaledTexture = null;
            m_readback = null;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            StopSharing();
            ReleaseCapture();
            Application.runInBackground = m_backgroundFlag;
        }

        private void OnDestroy()
        {
            if (m_cubeMaterial != null) Destroy(m_cubeMaterial);
            if (m_floorMaterial != null) Destroy(m_floorMaterial);
        }
    }
}
