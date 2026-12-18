using System;
using System.Text;
using Sawada.Cordex.ScreenShare;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class BROADCAST_QR : MonoBehaviour
{
    [SerializeField, InspectorName("URL"), Tooltip("視聴用のHTTP/HTTPS URL（UTF-8で78バイトまで）")]
    private string m_url;

    private Image m_image;
    private Texture2D m_texture;
    private Sprite m_sprite;
    private string m_displayedUrl;

    private void OnEnable()
    {
        m_image = GetComponent<Image>();
        Refresh();
    }

    private void Update()
    {
        if (m_url != m_displayedUrl) Refresh();
    }

    public void SetUrl(string url)
    {
        m_url = url;
        if (isActiveAndEnabled) Refresh();
    }

    private void Refresh()
    {
        m_displayedUrl = m_url;
        string url = m_url?.Trim();
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != "https" && uri.Scheme != "http") || Encoding.UTF8.GetByteCount(url) > 78)
        {
            Release();
            if (!string.IsNullOrEmpty(url))
                Debug.LogWarning("QRには78バイト以内のHTTP/HTTPS URLを指定してください。", this);
            return;
        }

        const int BORDER = 4;
        const int SIZE = SCREEN_SHARE_QR.SIZE + BORDER * 2;
        bool[,] grid = SCREEN_SHARE_QR.Encode(url);
        var pixels = new Color32[SIZE * SIZE];
        Array.Fill(pixels, (Color32)Color.white);
        for (int y = 0; y < SCREEN_SHARE_QR.SIZE; y++)
            for (int x = 0; x < SCREEN_SHARE_QR.SIZE; x++)
                if (grid[x, y])
                    pixels[(SIZE - 1 - BORDER - y) * SIZE + BORDER + x] = Color.black;

        if (m_texture == null)
        {
            m_texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false)
            {
                name = "Broadcast QR", hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            m_sprite = Sprite.Create(m_texture, new Rect(0, 0, SIZE, SIZE),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            m_sprite.hideFlags = HideFlags.HideAndDontSave;
        }
        m_texture.SetPixels32(pixels);
        m_texture.Apply(false);
        m_image.overrideSprite = m_sprite;
    }

    private void OnDisable() => Release();

    private void Release()
    {
        if (m_image != null && m_image.overrideSprite == m_sprite) m_image.overrideSprite = null;
        if (Application.isPlaying)
        {
            Destroy(m_sprite);
            Destroy(m_texture);
        }
        else
        {
            DestroyImmediate(m_sprite);
            DestroyImmediate(m_texture);
        }
        m_sprite = null;
        m_texture = null;
    }
}
