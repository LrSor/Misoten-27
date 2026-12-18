using System.Collections;
using UnityEngine;

//==================================================
// 「落書きクリーンアップ」の演出
//
// ・泡と水しぶき：モップでこすったところ（GRAFFITI_MOP が呼ぶ）
// ・汚れが 1 段階落ちたとき：壁の絵が、ふき取られるように端から入れかわる（GRAFFITI_WALL が呼ぶ）
//   ふき取っている境目から泡が出る
// ・全部きれいになったとき：光の帯が壁をサーッと横切る ＋ 泡と紙ふぶきがドッと出る
//   ＋「ピカピカ！」の文字がポンとはねる（GRAFFITI_GAME が呼ぶ）
//
// ・パーティクルは実行したときにこのスクリプトが作る（中身は下の数値で調整する）
// ・壁（Wall）に付けて使う。壁の手前の面は「壁の手前の位置」で決める
//==================================================
public class GRAFFITI_FX : MonoBehaviour
{
    [Header("共通")]
    [Tooltip("泡・しぶき・光の帯に使うマテリアル（丸くぼやけた画像のパーティクル用）")]
    [SerializeField] private Material m_material;

    [Tooltip("壁の絵の板（ふき取る演出・光の帯の大きさに使う）")]
    [SerializeField] private Renderer m_picture;

    [Tooltip("泡を出す位置を、壁の絵の板からどれだけ手前にするか（m）")]
    [SerializeField] private float m_frontOffset = 0.12f;

    [Header("泡")]
    [SerializeField] private Color m_foamColor = new Color(0.92f, 0.97f, 1f, 0.9f);
    [SerializeField] private Vector2 m_foamSize = new Vector2(0.08f, 0.26f);
    [SerializeField] private Vector2 m_foamLife = new Vector2(0.7f, 1.4f);

    [Header("水しぶき")]
    [SerializeField] private Color m_dropColor = new Color(0.55f, 0.85f, 1f, 0.9f);
    [SerializeField] private Vector2 m_dropSize = new Vector2(0.04f, 0.09f);
    [SerializeField] private float m_dropSpeed = 3.2f;

    [Header("こすったとき（1 回振るごと）")]
    [SerializeField] private int m_scrubFoam = 10;
    [SerializeField] private int m_scrubDrops = 8;

    [Header("汚れが 1 段階落ちたとき：ふき取り")]
    [Tooltip("ふき取りにかかる時間（秒）")]
    [SerializeField] private float m_wipeTime = 0.45f;

    [Tooltip("ふき取っている境目から、1 秒に出す泡の数")]
    [SerializeField] private float m_wipeFoamRate = 160f;

    [Header("全部きれいになったとき")]
    [Tooltip("光の帯が横切る時間（秒）")]
    [SerializeField] private float m_shineTime = 0.7f;

    [Tooltip("光の帯の明るさ（1 より大きいと、ブルームで光る）")]
    [SerializeField] private float m_shineGlow = 3f;

    [Tooltip("紙ふぶきの数")]
    [SerializeField] private int m_confettiCount = 90;

    [SerializeField] private Color[] m_confettiColors =
    {
        new Color(1f, 0.35f, 0.4f), new Color(1f, 0.8f, 0.2f), new Color(0.35f, 0.85f, 0.45f),
        new Color(0.3f, 0.65f, 1f), new Color(0.85f, 0.45f, 1f),
    };

    static readonly int BASE_MAP_ST = Shader.PropertyToID("_BaseMap_ST");
    static readonly int MAIN_TEX_ST = Shader.PropertyToID("_MainTex_ST");
    static readonly int BASE_MAP = Shader.PropertyToID("_BaseMap");
    static readonly int MAIN_TEX = Shader.PropertyToID("_MainTex");
    static readonly int BASE_COLOR = Shader.PropertyToID("_BaseColor");

    private ParticleSystem m_particles;     // 泡・しぶき・紙ふぶき（まとめて 1 つ）
    private Renderer m_overlay;             // ふき取り中の、前の絵
    private MaterialPropertyBlock m_overlayBlock;
    private Renderer m_shine;               // 光の帯
    private MaterialPropertyBlock m_shineBlock;
    private Coroutine m_wipe;
    private Coroutine m_shineRoutine;
    private bool m_wipeFromLeft = true;

    void Awake()
    {
        CreateParticles();
        CreateOverlay();
        CreateShine();
    }

    //==================================================
    // 作る
    //==================================================

    void CreateParticles()
    {
        if (m_material == null) return;

        GameObject go = new GameObject("FX_Foam");
        go.transform.SetParent(transform, false);
        go.layer = gameObject.layer;

        m_particles = go.AddComponent<ParticleSystem>();
        m_particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = m_particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 2000;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.startSize = 0.15f;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = m_particles.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = m_particles.shape;
        shape.enabled = false;

        // だんだん小さく、薄くなって消える
        ParticleSystem.SizeOverLifetimeModule size = m_particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.2f)));

        ParticleSystem.ColorOverLifetimeModule color = m_particles.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        // 少し空気に押されて、ゆっくりになる
        ParticleSystem.LimitVelocityOverLifetimeModule limit = m_particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 20f;
        limit.drag = 1.5f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = m_material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingFudge = -10f;   // 壁の絵より手前に見えるように
    }

    // ふき取り中に、前の絵を見せる板（壁の絵の板をまねて、少し手前に置く）
    void CreateOverlay()
    {
        if (m_picture == null) return;

        MeshFilter source = m_picture.GetComponent<MeshFilter>();
        if (source == null) return;

        GameObject go = new GameObject("FX_WipeOverlay");
        go.transform.SetParent(m_picture.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.002f / Mathf.Max(0.0001f, m_picture.transform.lossyScale.z));
        go.layer = m_picture.gameObject.layer;

        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = m_picture.sharedMaterials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.enabled = false;

        m_overlay = renderer;
        m_overlayBlock = new MaterialPropertyBlock();
    }

    // 全部きれいになったときに、壁を横切る光の帯
    void CreateShine()
    {
        if (m_material == null || m_picture == null) return;

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "FX_Shine";
        Collider collider = go.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        go.transform.SetParent(m_picture.transform, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        go.layer = m_picture.gameObject.layer;

        m_shine = go.GetComponent<Renderer>();
        m_shine.sharedMaterial = m_material;
        m_shine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_shine.enabled = false;
        m_shineBlock = new MaterialPropertyBlock();
    }

    //==================================================
    // 外から呼ぶ
    //==================================================

    // モップでこすった（world：壁の上のこすった場所、side：こすった向き ＋1 右 / －1 左）
    public void Scrub(Vector3 world, int side)
    {
        Vector3 front = FrontOf(world);
        Vector3 right = transform.right * side;

        for (int i = 0; i < m_scrubFoam; i++)
        {
            Vector3 p = front + transform.right * Random.Range(-0.35f, 0.35f) + transform.up * Random.Range(-0.25f, 0.25f);
            EmitFoam(p, (Random.insideUnitSphere * 0.3f + Vector3.up * 0.15f));
        }

        for (int i = 0; i < m_scrubDrops; i++)
        {
            Vector3 dir = (right * Random.Range(0.4f, 1f) + Vector3.up * Random.Range(0.3f, 1f) - transform.forward * Random.Range(0.3f, 0.9f)).normalized;
            EmitDrop(front, dir * m_dropSpeed * Random.Range(0.6f, 1.2f));
        }
    }

    // カメラから見て、モップの頭の先にある壁の場所をこすった（GRAFFITI_MOP が呼ぶ）
    public void ScrubFromView(Vector3 eye, Vector3 head, int side)
    {
        if (m_picture == null) return;

        Transform picture = m_picture.transform;
        Plane plane = new Plane(picture.forward, picture.position);
        Ray ray = new Ray(eye, head - eye);

        if (!plane.Raycast(ray, out float distance)) return;

        // 壁の絵の中におさめる
        Vector3 local = picture.InverseTransformPoint(ray.GetPoint(distance));
        local.x = Mathf.Clamp(local.x, -0.45f, 0.45f);
        local.y = Mathf.Clamp(local.y, -0.45f, 0.45f);

        Scrub(picture.TransformPoint(local), side);
    }

    // 壁の絵を、前の絵からふき取るように入れかえる（oldTexture：前の絵）
    public void Wipe(Texture oldTexture)
    {
        if (m_overlay == null || oldTexture == null) return;

        if (m_wipe != null) StopCoroutine(m_wipe);
        m_wipe = StartCoroutine(WipeRoutine(oldTexture, m_wipeFromLeft));
        m_wipeFromLeft = !m_wipeFromLeft;
    }

    // 全部きれいになった
    public void Shine(Transform text)
    {
        if (m_shineRoutine != null) StopCoroutine(m_shineRoutine);
        m_shineRoutine = StartCoroutine(ShineRoutine());

        BurstConfetti();

        if (text != null) StartCoroutine(PopRoutine(text));
    }

    // 最初の状態に戻す
    public void ResetFx()
    {
        StopAllCoroutines();
        m_wipe = null;
        m_shineRoutine = null;

        if (m_overlay != null) m_overlay.enabled = false;
        if (m_shine != null) m_shine.enabled = false;
        if (m_particles != null) m_particles.Clear();
    }

    //==================================================
    // 演出の中身
    //==================================================

    IEnumerator WipeRoutine(Texture oldTexture, bool fromLeft)
    {
        m_overlay.GetPropertyBlock(m_overlayBlock);
        m_overlayBlock.SetTexture(BASE_MAP, oldTexture);
        m_overlayBlock.SetTexture(MAIN_TEX, oldTexture);
        m_overlay.enabled = true;

        Transform overlay = m_overlay.transform;
        Vector3 basePos = overlay.localPosition;
        float foam = 0f;

        for (float t = 0f; t < m_wipeTime; t += Time.deltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / m_wipeTime);   // ふき取った割合
            float rest = 1f - p;                                    // まだ残っている割合

            // 残っている部分だけ前の絵を見せる（左からふくときは右側が残る）
            float center = fromLeft ? p * 0.5f : -p * 0.5f;
            overlay.localScale = new Vector3(Mathf.Max(0.0001f, rest), 1f, 1f);
            overlay.localPosition = new Vector3(center, basePos.y, basePos.z);

            Vector4 st = new Vector4(rest, 1f, fromLeft ? p : 0f, 0f);
            m_overlayBlock.SetVector(BASE_MAP_ST, st);
            m_overlayBlock.SetVector(MAIN_TEX_ST, st);
            m_overlay.SetPropertyBlock(m_overlayBlock);

            // 境目から泡を出す
            foam += m_wipeFoamRate * Time.deltaTime;
            float edge = fromLeft ? p - 0.5f : 0.5f - p;

            while (foam >= 1f)
            {
                foam -= 1f;
                Vector3 local = new Vector3(edge, Random.Range(-0.5f, 0.5f), 0f);
                Vector3 world = m_picture.transform.TransformPoint(local);
                EmitFoam(FrontOf(world), Random.insideUnitSphere * 0.25f + Vector3.up * 0.1f);
            }

            yield return null;
        }

        m_overlay.enabled = false;
        overlay.localPosition = basePos;
        overlay.localScale = Vector3.one;
        m_wipe = null;
    }

    IEnumerator ShineRoutine()
    {
        Transform shine = m_shine != null ? m_shine.transform : null;

        // ふき取りが終わるころに、光の帯を出す
        yield return new WaitForSeconds(m_wipeTime * 0.8f);

        if (shine != null)
        {
            m_shine.enabled = true;
            Vector3 basePos = new Vector3(0f, 0f, -0.004f / Mathf.Max(0.0001f, m_picture.transform.lossyScale.z));

            for (float t = 0f; t < m_shineTime; t += Time.deltaTime)
            {
                float p = t / m_shineTime;
                float x = Mathf.Lerp(-0.8f, 0.8f, p);
                float fade = Mathf.Sin(p * Mathf.PI);

                shine.localPosition = basePos + new Vector3(x, 0f, 0f);
                shine.localScale = new Vector3(0.12f, 1.15f, 1f);

                Color color = Color.white * (m_shineGlow * fade);
                color.a = 0.85f * fade;
                m_shine.GetPropertyBlock(m_shineBlock);
                m_shineBlock.SetColor(BASE_COLOR, color);
                m_shine.SetPropertyBlock(m_shineBlock);

                yield return null;
            }

            m_shine.enabled = false;
        }

        m_shineRoutine = null;
    }

    // 「ピカピカ！」の文字をポンとはねさせる
    IEnumerator PopRoutine(Transform text)
    {
        Vector3 baseScale = Vector3.one;
        const float time = 0.5f;

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float p = t / time;
            // 大きく出て、少し縮んでから元の大きさへ
            float s = 1f + 0.8f * Mathf.Exp(-6f * p) * Mathf.Cos(p * Mathf.PI * 3f);
            text.localScale = baseScale * s;
            yield return null;
        }

        text.localScale = baseScale;
    }

    void BurstConfetti()
    {
        if (m_particles == null || m_picture == null) return;

        Bounds b = m_picture.bounds;

        // 泡をたくさん
        for (int i = 0; i < 60; i++)
        {
            Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), b.center.z);
            EmitFoam(FrontOf(p), Random.insideUnitSphere * 0.4f + Vector3.up * 0.3f);
        }

        // 紙ふぶき：壁の下の両はしから、上へ吹き上がって落ちてくる
        if (m_confettiColors == null || m_confettiColors.Length == 0) return;

        for (int i = 0; i < m_confettiCount; i++)
        {
            bool left = (i & 1) == 0;
            Vector3 from = new Vector3(left ? b.min.x : b.max.x, b.min.y + 0.2f, b.center.z);
            Vector3 dir = new Vector3(left ? Random.Range(0.2f, 0.8f) : Random.Range(-0.8f, -0.2f), 1f, -Random.Range(0.2f, 0.6f)).normalized;

            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            e.position = FrontOf(from);
            e.velocity = dir * Random.Range(4f, 7f);
            e.startSize = Random.Range(0.06f, 0.12f);
            e.startLifetime = Random.Range(1.6f, 2.4f);
            e.startColor = m_confettiColors[Random.Range(0, m_confettiColors.Length)];
            e.rotation = Random.Range(0f, 360f);
            m_particles.Emit(e, 1);
        }

        // 紙ふぶきは重力で落ちる（泡も少しだけ落ちるが、すぐ消えるので目立たない）
        ParticleSystem.MainModule main = m_particles.main;
        main.gravityModifier = 0.6f;
        StartCoroutine(ResetGravityLater());
    }

    IEnumerator ResetGravityLater()
    {
        yield return new WaitForSeconds(2.5f);

        if (m_particles != null)
        {
            ParticleSystem.MainModule main = m_particles.main;
            main.gravityModifier = 0f;
        }
    }

    //==================================================
    // パーティクルを 1 つ出す
    //==================================================

    void EmitFoam(Vector3 position, Vector3 velocity)
    {
        if (m_particles == null) return;

        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        e.position = position;
        e.velocity = velocity;
        e.startSize = Random.Range(m_foamSize.x, m_foamSize.y);
        e.startLifetime = Random.Range(m_foamLife.x, m_foamLife.y);
        e.startColor = m_foamColor;
        m_particles.Emit(e, 1);
    }

    void EmitDrop(Vector3 position, Vector3 velocity)
    {
        if (m_particles == null) return;

        // しぶきは自分で落ちるように、下向きの速さを足しておく（重力の代わり）
        ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
        e.position = position;
        e.velocity = velocity + Vector3.down * 0.5f;
        e.startSize = Random.Range(m_dropSize.x, m_dropSize.y);
        e.startLifetime = Random.Range(0.35f, 0.6f);
        e.startColor = m_dropColor;
        m_particles.Emit(e, 1);
    }

    // 壁の絵の板の、少し手前（カメラ側）の位置
    Vector3 FrontOf(Vector3 world)
    {
        if (m_picture == null) return world;

        Transform picture = m_picture.transform;
        Vector3 local = picture.InverseTransformPoint(world);
        Vector3 onWall = picture.TransformPoint(new Vector3(local.x, local.y, 0f));

        // 板の向き（Quad はカメラ側＝ -forward が表）
        return onWall - picture.forward * m_frontOffset;
    }
}
