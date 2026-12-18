using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;


/*
 * Kumei    26/10/14
 * 
 * アーマーインベントリ UI制御
 */
public class PlayerInventoryUI : MonoBehaviour
{
    private Inventory m_playerInventory;

    private readonly List<Image> m_backImages = new();

    [SerializeField] private List<Camera> m_itemPreviewCameraList;
    readonly List<RenderTexture> m_networkTextures = new();
    readonly List<RawImage> m_networkImages = new();

    public void ConfigureNetworkDisplay(Canvas display)
    {
        // This existing HUD was laid out at 1920x1080 with a fixed pixel offset.
        // Scale it to the current window so its bottom slots remain on-screen.
        var scaler = display.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
        }
        var children = display.GetComponentsInChildren<Transform>(true);
        m_backImages.Clear();
        for (int i = 0; i < m_itemPreviewCameraList.Count; i++)
        {
            var back = children.FirstOrDefault(t => t.name == "back" + (i + 1))?.GetComponent<Image>();
            var slot = children.FirstOrDefault(t => t.name == "slot" + (i + 1));
            var image = slot != null ? slot.GetComponent<RawImage>() : null;
            var camera = m_itemPreviewCameraList[i];
            if (back == null || image == null || camera == null)
                throw new System.InvalidOperationException("PlayerDisplay preview slot references are missing");
            m_backImages.Add(back);
            // Separate runtime textures prevent slots and participants from overwriting each other.
            var texture = camera.targetTexture != null ? new RenderTexture(camera.targetTexture)
                : new RenderTexture(256, 256, 24);
            texture.name = "Network armor preview " + (i + 1);
            texture.hideFlags = HideFlags.DontSave;
            m_networkTextures.Add(texture);
            m_networkImages.Add(image);
            camera.targetTexture = texture;
            // The player prefab keeps the shared ItemPreview parent inactive.
            camera.transform.parent.gameObject.SetActive(true);
            camera.gameObject.SetActive(true);
            camera.enabled = true;
            image.texture = texture;
        }
        display.targetDisplay = 0;
    }

    void OnDestroy()
    {
        for (int i = 0; i < m_networkImages.Count; i++)
            if (m_networkImages[i] != null && m_networkImages[i].texture == m_networkTextures[i])
                m_networkImages[i].texture = null;
        foreach (var texture in m_networkTextures)
        {
            texture.Release();
            Destroy(texture);
        }
    }

    private void Start()
    {
        m_playerInventory = GetComponent<Inventory>();
    }

    // 選択中の背景は白、未選択は #737373 にする
    public void UpdateArmorSelectionColor(int index)
    {
        Color unselectedColor = new Color32(115, 115, 115, 255);
        for (int i = 0; i < m_backImages.Count; i++)
        {
            m_backImages[i].color = i == index ? Color.white : unselectedColor;
        }
    }

    // アーマーの表示を更新する
    public void UpdateArmorDisplay(int index, BaseArmorSO armor)
    {
        if (index < 0 || index >= m_itemPreviewCameraList.Count) return;

        // armorの情報をUIに反映する
        if (armor != null)
        {
            // 位置調整
            GameObject itemPreview = Instantiate(armor.m_wardrobeIcon, m_itemPreviewCameraList[index].transform);
            itemPreview.transform.localPosition = new Vector3(0, 0, 5);

            int previewLayer = LayerMask.NameToLayer("ItemPreview");
            if (previewLayer >= 0)
                foreach (var renderer in itemPreview.GetComponentsInChildren<Renderer>(true))
                    renderer.gameObject.layer = previewLayer;

            // カメラ表示設定
            ItemPreviewCameraVisibility camVisibility = itemPreview.AddComponent<ItemPreviewCameraVisibility>();
            camVisibility.SetTargetCamera(m_itemPreviewCameraList[index]);
        }
    }

    // 指定カメラの子オブジェクトを削除する
    public void ClearItemPreview(int index)
    {
        if (index < 0 || index >= m_itemPreviewCameraList.Count) return;

        Camera targetCamera = m_itemPreviewCameraList[index];
        foreach (Transform child in targetCamera.transform)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }
}
