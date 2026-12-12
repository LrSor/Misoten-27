using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

// 仕様書の数字は共通のアトラスに入っている。文字ごとの幅で中央または左に揃える。
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LIU_SPRITE_NUMBER : MaskableGraphic
{
    [SerializeField] private Sprite[] m_glyphs;
    [SerializeField, Min(0)] private int m_value;
    [SerializeField] private bool m_showMultiplierFlag;
    [SerializeField] private bool m_alignLeftFlag;

    public override Texture mainTexture => m_glyphs != null && m_glyphs.Length > 0 && m_glyphs[0] != null
        ? m_glyphs[0].texture : base.mainTexture;

    public void SetValue(int value)
    {
        value = Mathf.Max(0, value);
        if (m_value == value) return;
        m_value = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (m_glyphs == null || m_glyphs.Length < 11) return;
        string characters = (m_showMultiplierFlag ? "×" : "") + m_value.ToString();
        Rect area = GetPixelAdjustedRect();
        const float gap = 0.025f;
        float width = 0f;
        foreach (char character in characters)
        {
            Sprite glyph = m_glyphs[character == '×' ? 10 : character - '0'];
            if (glyph == null) return;
            width += glyph.rect.width / 490f + gap;
        }
        width -= gap;
        float height = Mathf.Min(area.height, area.width / width);
        float x = m_alignLeftFlag ? area.xMin : area.center.x - width * height * 0.5f;
        foreach (char character in characters)
        {
            Sprite glyph = m_glyphs[character == '×' ? 10 : character - '0'];
            Vector2 size = glyph.rect.size * (height / 490f);
            float y = area.center.y - size.y * 0.5f;
            Vector4 uv = DataUtility.GetOuterUV(glyph);
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), color, new Vector2(uv.x, uv.y));
            mesh.AddVert(new Vector3(x, y + size.y), color, new Vector2(uv.x, uv.w));
            mesh.AddVert(new Vector3(x + size.x, y + size.y), color, new Vector2(uv.z, uv.w));
            mesh.AddVert(new Vector3(x + size.x, y), color, new Vector2(uv.z, uv.y));
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first + 2, first + 3, first);
            x += size.x + gap * height;
        }
    }
}
