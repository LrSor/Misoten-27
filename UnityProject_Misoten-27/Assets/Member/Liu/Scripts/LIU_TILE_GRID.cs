using UnityEngine;
using UnityEngine.UI;

// 1 枚の UI メッシュで全パネルを描画。画面サイズが変わった時だけ並びを作り直す。
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LIU_TILE_GRID : Graphic
{
    private struct TILE
    {
        public Color m_tint;
        public float m_coverDelay;
        public float m_revealDelay;
        public float m_direction;
    }

    private int m_rows;
    private int m_columns;
    private int m_seed;
    private TILE[] m_tiles;
    private float m_progress;
    private bool m_revealFlag;

    public void Initialize(int rows, int seed)
    {
        m_rows = Mathf.Clamp(rows, 4, 12);
        m_seed = seed;
        raycastTarget = false;
        SetVerticesDirty();
    }

    public void Draw(float progress, bool revealFlag)
    {
        m_progress = Mathf.Clamp01(progress);
        m_revealFlag = revealFlag;
        SetVerticesDirty();
    }

    private void ArrangeTiles(int columns)
    {
        m_columns = columns;
        int count = columns * m_rows;
        m_tiles = new TILE[count];
        var random = new System.Random(m_seed);
        int[] order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        Shuffle(order, random);
        int accent = 0;
        foreach (int i in order)
        {
            // ロゴの後ろは青、外側には毎回 3 色のアクセントを分散させる。
            float x = Mathf.Abs((i % columns + 0.5f) / columns - 0.5f);
            float y = Mathf.Abs((i / columns + 0.5f) / m_rows - 0.5f);
            int choice = x < 0.29f && y < 0.20f ? -1 : accent++ % 16;
            m_tiles[i].m_tint = choice switch
            {
                0 => new Color32(255, 235, 56, 255),
                1 or 2 => new Color32(249, 251, 255, 255),
                3 or 4 or 5 or 6 => new Color32(104, 230, 251, 255),
                _ => new Color32(42, (byte)random.Next(94, 121), 239, 255)
            };
            m_tiles[i].m_direction = random.Next(2) == 0 ? -1f : 1f;
        }

        // 先頭と最後の数枚に、単独で飛ぶ時間を残す。
        Shuffle(order, random);
        for (int i = 0; i < count; i++)
            m_tiles[order[i]].m_coverDelay = Mathf.Pow(i / (count - 1f), 0.72f) * 0.64f;
        Shuffle(order, random);
        for (int i = 0; i < count; i++)
            m_tiles[order[i]].m_revealDelay = Mathf.Pow(i / (count - 1f), 1.35f) * 0.64f;
    }

    private static void Shuffle(int[] order, System.Random random)
    {
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        if (m_rows == 0 || bounds.height <= 0f || bounds.width <= 0f) return;

        float side = bounds.height / m_rows;
        int columns = Mathf.Clamp(Mathf.CeilToInt(bounds.width / side), 1, 48);
        if (m_columns != columns) ArrangeTiles(columns);
        float width = Mathf.Max(side, bounds.width / columns);

        // 回転中の面と影を、静止したタイルより手前に描く。
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < m_tiles.Length; i++)
            {
                TILE tile = m_tiles[i];
                float delay = m_revealFlag ? tile.m_revealDelay : tile.m_coverDelay;
                float progress = Mathf.Clamp01((m_progress - delay) / 0.36f);
                float fold = m_revealFlag ? progress : 1f - progress;
                if (fold >= 1f || (fold > 0f) != (pass == 1)) continue;

                Vector2 center = bounds.center + new Vector2(
                    (i % columns + 0.5f - columns * 0.5f) * width,
                    (i / columns + 0.5f - m_rows * 0.5f) * side);
                DrawPanel(mesh, center, width, side, tile, fold);
            }
        }
    }

    private void DrawPanel(VertexHelper mesh, Vector2 center, float width, float side, TILE tile, float fold)
    {
        float angle = Mathf.SmoothStep(0f, 1f, fold);
        float flight = fold * fold;
        float direction = tile.m_direction;
        if (m_revealFlag && tile.m_revealDelay > 0.59f)
        {
            // 最後の数枚は外側へ飛びながら小さくなる。
            Vector2 outward = (center - rectTransform.rect.center).normalized;
            center += (outward + new Vector2(direction * 0.35f, 0.45f)) * (side * 1.8f * flight);
            angle *= 0.56f;
        }
        else
        {
            center += new Vector2(direction, m_revealFlag ? 0.7f : -0.4f) * (flight * side * 0.38f);
        }

        float scale = 1f - flight * 0.86f;
        float turn = angle * Mathf.PI * 0.5f;
        float tilt = direction * flight * (m_revealFlag ? 0.88f : 0.24f);
        Vector2 right = new Vector2(Mathf.Cos(tilt), Mathf.Sin(tilt));
        Vector2 up = new Vector2(-right.y, right.x);
        // 半ピクセルずつ重ね、閉じた時の解像度依存の隙間を防止。
        Vector2 half = right * ((width + 1f) * 0.5f * scale * Mathf.Cos(turn));
        float depth = Mathf.Sin(turn) * direction;
        Vector2 top = up * ((side + 1f) * 0.5f * scale);
        Vector2 left = top * (1f - depth * 0.17f);
        Vector2 rightTop = top * (1f + depth * 0.17f);
        Vector2 a = center - half - left;
        Vector2 b = center - half + left;
        Vector2 c = center + half + rightTop;
        Vector2 d = center + half - rightTop;

        Color tint = tile.m_tint;
        tint.a = Mathf.Clamp01((1f - fold) * 6f);
        if (fold > 0f)
        {
            Vector2 offset = new Vector2(0.11f, -0.13f) * (side * Mathf.Abs(depth));
            Color shadow = new Color(0.02f, 0.05f, 0.24f, 0.29f * tint.a);
            AddFace(mesh, a + offset, b + offset, c + offset, d + offset, shadow, shadow);
            Vector2 edge = right * (depth * side * 0.065f * scale);
            Color rim = Color.Lerp(tint, Color.white, 0.64f);
            rim.a = tint.a;
            if (direction > 0f) AddFace(mesh, d, c, c + edge, d + edge, rim, rim);
            else AddFace(mesh, a + edge, b + edge, b, a, rim, rim);
        }

        float light = 1f - 0.19f * Mathf.Abs(depth);
        Color lower = tint * (light * 0.92f);
        Color upper = tint * (light * 1.04f);
        lower.a = upper.a = tint.a;
        AddFace(mesh, a, b, c, d, lower, upper);
        Vector2 lip = up * (Mathf.Max(1.4f, side * 0.012f) * scale);
        AddFace(mesh, a, a + lip, d + lip, d, lower * 0.85f, lower);
        Color seam = new Color(0.03f, 0.12f, 0.41f, 0.13f * tint.a);
        Vector2 inset = right * (lip.magnitude * Mathf.Cos(turn));
        AddFace(mesh, a, b, b + inset, a + inset, seam, seam);
    }

    private static void AddFace(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color32 lower, Color32 upper)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a, lower, Vector2.zero);
        mesh.AddVert(b, upper, Vector2.zero);
        mesh.AddVert(c, upper, Vector2.zero);
        mesh.AddVert(d, lower, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
}
