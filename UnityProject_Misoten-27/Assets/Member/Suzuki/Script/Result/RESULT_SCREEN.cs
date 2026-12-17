using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sawada.Cordex;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

//==================================================
// リザルト画面の進行（仕様書版）
//
//   ① 表彰台演出（3D）
//        4人を順位に合わせて表彰台に並べる（文字・数字・UI は出さない）
//        全体 → 1位をスポットライトと紙吹雪で強調 → 暗転
//   ② 業務評価シート（2D）… RESULT_SHEET
//        プレイヤー名 / 総合順位 / 星の数 / 運動データ数 を順番に出す
//   ③ 評価スタンプ（2D）… RESULT_SHEET
//   → 一連の演出が終わったら「次へ」の入力を受け付けて、タイトル（待機画面）へ戻る
//
// 順位：澤田さんの TitleLobbyFlow.ResultEntries（通信で届く）
// 星・運動データ：RESULT_STATS（自分の PC で数えたもの）
// このシーンを直接再生したときは、仮の結果で動く（Inspector の「デバッグ」）
//==================================================
public class RESULT_SCREEN : MonoBehaviour
{
    public const int MAX_PLAYERS = 4;

    // 1 人分の結果
    public struct ENTRY
    {
        public int m_playerNumber;   // 1 ～ 4
        public int m_rank;           // 1 ～ 4
    }

    [Header("表彰台（左から置いた順ではなく、順位の順に入れる：1位, 2位, 3位, 4位）")]
    [Tooltip("プレイヤーを立たせる位置（表彰台の上）")]
    [SerializeField] private Transform[] m_standPoints = new Transform[MAX_PLAYERS];

    [Tooltip("プレイヤーのプレハブ（Player_ver3）。空欄なら仮のカプセル")]
    [SerializeField] private GameObject m_playerModelPrefab;

    [Tooltip("プレハブの中で、見た目だけの部分（足元が原点）")]
    [SerializeField] private string m_modelPath = "PlayerBody/Model";

    [Tooltip("プレハブのモデルの大きさ")]
    [SerializeField] private float m_modelScale = 1f;

    [Tooltip("足元の高さの微調整（＋で上がる）。モデルの足元は自動で表彰台の上に合わせる")]
    [SerializeField] private float m_footOffset = 0f;

    [SerializeField] private Material m_placeholderMaterial;

    [SerializeField] private Color[] m_playerColors =
    {
        new Color(1f, 0.35f, 0.35f),
        new Color(0.35f, 0.6f, 1f),
        new Color(0.4f, 0.9f, 0.45f),
        new Color(1f, 0.85f, 0.25f)
    };

    [Header("動き")]
    [Tooltip("順位ごとのアニメーション（1位, 2位, 3位, 4位）。空欄ならプレイヤーの待機アニメーション")]
    [SerializeField] private RuntimeAnimatorController[] m_rankAnimations = new RuntimeAnimatorController[MAX_PLAYERS];
    [SerializeField] private float m_winnerJumpHeight = 0.6f;
    [SerializeField] private float m_winnerJumpTime = 0.45f;
    [SerializeField] private int m_winnerJumpCount = 2;
    [Tooltip("4位を後ろに下げる距離")]
    [SerializeField] private float m_lastPlaceBack = 0.3f;

    [Header("カメラ")]
    [SerializeField] private Camera m_camera;
    [Tooltip("最初の、4人全員が見える位置")]
    [SerializeField] private Transform m_overviewPoint;
    [Tooltip("1位を強調するときのカメラの位置")]
    [SerializeField] private Transform m_winnerPoint;

    [Header("1位の強調")]
    [SerializeField] private Light m_spotLight;
    [SerializeField] private float m_spotIntensity = 60f;

    [Header("暗転")]
    [SerializeField] private Image m_fade;

    [Header("評価シート")]
    [SerializeField] private RESULT_SHEET m_sheet;

    [Header("時間（秒）")]
    [SerializeField] private float m_fadeTime = 0.8f;
    [SerializeField] private float m_overviewTime = 2.5f;
    [SerializeField] private float m_cameraMoveTime = 1.2f;
    [SerializeField] private float m_winnerTime = 3f;
    [SerializeField] private float m_inputDelay = 0.3f;

    [Header("戻り先（通信していないときだけ使う）")]
    [Tooltip("通信がつながっていないとタイトルで全員を待てないので、通信シーンへ戻す")]
    [SerializeField] private string m_fallbackSceneName = "ConnectScene";

    [Header("デバッグ（このシーンを直接再生したとき）")]
    [SerializeField, Range(1, MAX_PLAYERS)] private int m_debugPlayerCount = 4;
    [SerializeField, Range(1, MAX_PLAYERS)] private int m_debugLocalPlayer = 1;
    [SerializeField] private int m_debugStars = 12;
    [SerializeField] private int m_debugData = 5;

    private readonly List<ENTRY> m_entries = new List<ENTRY>();
    // model：表彰台に置く入れ物 / pose：動かす中身 / basePosition：中身の元の位置
    private readonly List<(Transform model, Transform pose, Vector3 basePosition, int rank, float phase)> m_models =
        new List<(Transform, Transform, Vector3, int, float)>();

    private Transform m_winnerModel;
    private bool m_isWinnerTime;
    private float m_winnerStartTime;
    private ParticleSystem m_confetti;
    private bool m_isFinished;
    private bool m_isLeaving;

    //==================================================

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        BuildEntries();
        PlaceModels();
        StartCoroutine(GroundModelsLater());
        CreateConfetti();

        if (m_spotLight != null) m_spotLight.enabled = false;
        if (m_sheet != null) m_sheet.Hide();

        SetCamera(m_overviewPoint);
        SetFade(1f);

        StartCoroutine(Play());
    }

    void Update()
    {
        AnimateModels();

        if (m_isFinished && !m_isLeaving && IsNextPressed())
        {
            Leave();
        }
    }

    //==================================================
    // 結果を集める
    //==================================================

    void BuildEntries()
    {
        m_entries.Clear();

        TitleLobbyFlow flow = TitleLobbyFlow.Current;
        var results = flow != null ? flow.ResultEntries : null;

        if (results != null && results.Count > 0)
        {
            // 順位の付いていない人（スコアを出せなかった人）は最下位扱い
            int lastRank = results.Where(e => e.submitted && e.rank > 0).Select(e => e.rank).DefaultIfEmpty(0).Max();

            foreach (var result in results.OrderBy(e => e.submitted && e.rank > 0 ? e.rank : 99).ThenBy(e => e.id))
            {
                m_entries.Add(new ENTRY
                {
                    m_playerNumber = result.id,
                    m_rank = result.submitted && result.rank > 0 ? result.rank : ++lastRank
                });
            }

            return;
        }

        // 直接再生：仮の結果
        for (int i = 0; i < m_debugPlayerCount; i++)
        {
            m_entries.Add(new ENTRY { m_playerNumber = i + 1, m_rank = i + 1 });
        }
    }

    int LocalPlayerNumber
    {
        get
        {
            if (TitleLobbyFlow.Current != null && TitleLobbyFlow.Current.PlayerNumber > 0)
                return TitleLobbyFlow.Current.PlayerNumber;

            if (RESULT_STATS.LocalPlayerNumber > 0)
                return RESULT_STATS.LocalPlayerNumber;

            return m_debugLocalPlayer;
        }
    }

    //==================================================
    // 表彰台にプレイヤーを並べる
    //==================================================

    void PlaceModels()
    {
        foreach (ENTRY entry in m_entries)
        {
            int slot = Mathf.Clamp(entry.m_rank, 1, MAX_PLAYERS) - 1;

            // 同じ順位が何人かいるときは、空いている下の台へ
            while (slot < MAX_PLAYERS && m_models.Any(m => m.rank - 1 == slot)) slot++;

            if (slot >= MAX_PLAYERS || slot >= m_standPoints.Length || m_standPoints[slot] == null) continue;

            Transform model = CreateModel(entry.m_playerNumber, slot + 1);
            model.SetParent(m_standPoints[slot], false);
            model.localPosition = Vector3.zero;

            // カメラの方を向かせる
            if (m_camera != null && m_overviewPoint != null)
            {
                Vector3 look = m_overviewPoint.position - model.position;
                look.y = 0f;

                if (look.sqrMagnitude > 0.001f) model.rotation = Quaternion.LookRotation(look);
            }

            Transform pose = model.childCount > 0 ? model.GetChild(0) : model;
            GroundPose(model, pose);
            m_models.Add((model, pose, pose.localPosition, slot + 1, Random.Range(0f, 6f)));

            if (slot == 0) m_winnerModel = model;
        }
    }

    Transform CreateModel(int playerNumber, int rank)
    {
        Color color = playerNumber - 1 < m_playerColors.Length ? m_playerColors[playerNumber - 1] : Color.white;
        GameObject model;

        if (m_playerModelPrefab != null)
        {
            model = new GameObject("Player" + playerNumber);

            GameObject visual = CreatePlayerVisual();
            visual.transform.SetParent(model.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * m_modelScale;
            visual.SetActive(true);
            SetupAnimator(visual, rank);

            // ゲーム終了時に着ていた装備にする（記録がない＝確認で直接再生したときは、元のプレイヤーのまま）
            if (RESULT_STATS.TryGetArmor(playerNumber, out BaseArmorSO armor))
            {
                ApplyArmor(visual.transform, armor);
            }
        }
        else
        {
            // 仮：プレイヤー色のカプセル＋目印の頭
            model = new GameObject("Player" + playerNumber);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(model.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            Destroy(body.GetComponent<Collider>());
            Paint(body, color);

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.transform.SetParent(body.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.45f, 0.38f);
            visor.transform.localScale = new Vector3(0.7f, 0.18f, 0.3f);
            Destroy(visor.GetComponent<Collider>());
            Paint(visor, new Color(0.1f, 0.1f, 0.15f));
        }

        model.name = "Player" + playerNumber;
        return model.transform;
    }

    // 見た目のいちばん下（足元）が、表彰台の上（model の位置）に来るように中身を上下させる
    void GroundPose(Transform model, Transform pose)
    {
        Renderer[] renderers = pose.GetComponentsInChildren<Renderer>();
        bool hasBounds = false;
        Bounds bounds = default;

        foreach (Renderer r in renderers)
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;

            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!hasBounds) return;

        float lift = model.position.y - bounds.min.y + m_footOffset;
        pose.position += new Vector3(0f, lift, 0f);
    }

    // 服が骨に付くのは 1～2 フレーム後なので、少し待ってからもう一度合わせる
    IEnumerator GroundModelsLater()
    {
        yield return null;
        yield return null;

        for (int i = 0; i < m_models.Count; i++)
        {
            var (model, pose, basePosition, rank, phase) = m_models[i];

            if (model == null || pose == null) continue;

            // いったん元の位置に戻してから測る（揺れの分を含めないように）
            pose.localPosition = basePosition;
            pose.localRotation = Quaternion.identity;
            GroundPose(model, pose);

            m_models[i] = (model, pose, pose.localPosition, rank, phase);
        }
    }

    // プレハブから「見た目だけ」を作る（動き・入力・通信・カメラなどのスクリプトは持ってこない）
    GameObject CreatePlayerVisual()
    {
        Transform source = m_playerModelPrefab.transform.Find(m_modelPath);

        if (source == null) source = m_playerModelPrefab.transform;

        // いったん非表示の入れ物の下に作って、余計なものを止めてから表示する
        GameObject holder = new GameObject("Holder");
        holder.SetActive(false);

        GameObject visual = Instantiate(source.gameObject, holder.transform);
        visual.name = "Model";

        foreach (MonoBehaviour script in visual.GetComponentsInChildren<MonoBehaviour>(true))
        {
            // 服を骨に合わせる部品（澤田さん）だけ動かす
            bool isWardrobe = script is Sawada.Cordex.AutoRigWardrobe || script is Sawada.Cordex.AutoRigSlot;
            script.enabled = isWardrobe;
        }

        foreach (Collider c in visual.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
        foreach (Camera cam in visual.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
        foreach (AudioListener listener in visual.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;

        visual.transform.SetParent(null, false);
        Destroy(holder);

        return visual;
    }

    // 装備の見た目にする（澤田さんの CharacterAmorController と同じやり方：TemporaryOutfit の中身を入れ替える）
    static void ApplyArmor(Transform visual, BaseArmorSO armor)
    {
        Transform outfit = FindDeep(visual, "TemporaryOutfit");

        if (outfit == null)
        {
            Debug.LogWarning("RESULT_SCREEN: TemporaryOutfit が見つからないので、装備の見た目を変えられません（" +
                             DescribeChildren(visual) + "）", visual);
            return;
        }

        Debug.Log("RESULT_SCREEN: 装備を反映 → " + (armor != null ? armor.name : "なし"), visual);

        for (int i = outfit.childCount - 1; i >= 0; i--)
        {
            Transform child = outfit.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        if (armor != null && armor.m_temporaryOutfit != null)
        {
            foreach (GameObject part in armor.m_temporaryOutfit)
            {
                if (part != null) Instantiate(part, outfit, false);
            }
        }

        var slot = outfit.GetComponent<Sawada.Cordex.AutoRigSlot>();

        if (slot != null) slot.Synchronize();
    }

    // 子・孫の中から名前で探す
    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }

        return null;
    }

    static string DescribeChildren(Transform parent)
    {
        var names = new List<string>();

        foreach (Transform child in parent) names.Add(child.name);

        return parent.name + " の子：" + string.Join(", ", names);
    }

    void Paint(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();

        if (m_placeholderMaterial != null) renderer.sharedMaterial = m_placeholderMaterial;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        renderer.SetPropertyBlock(block);
    }

    // 動き：全員、待機アニメーションで自然に立つ。1位だけ、強調のときにジャンプする
    void AnimateModels()
    {
        float winnerTime = m_isWinnerTime ? Time.time - m_winnerStartTime : -1f;

        foreach (var (model, pose, basePosition, rank, phase) in m_models)
        {
            if (model == null || pose == null) continue;

            Vector3 position = basePosition;

            if (rank == 1 && winnerTime >= 0f)
            {
                position.y += WinnerJump(winnerTime);
            }
            else if (rank == MAX_PLAYERS)
            {
                // 4位は少しだけ後ろに下がって立つ
                position.z -= m_lastPlaceBack;
            }

            pose.localPosition = position;
            pose.localRotation = Quaternion.identity;
        }
    }

    // 1位のジャンプの高さ（m_winnerJumpCount 回だけ跳ぶ）
    float WinnerJump(float time)
    {
        if (m_winnerJumpTime <= 0f) return 0f;

        int count = Mathf.FloorToInt(time / m_winnerJumpTime);

        if (count >= m_winnerJumpCount) return 0f;

        float x = time / m_winnerJumpTime - count;
        return m_winnerJumpHeight * 4f * x * (1f - x);
    }

    // 待機アニメーションにする（順位ごとのアニメーションが入っていれば、そちらを使う）
    void SetupAnimator(GameObject visual, int rank)
    {
        Animator animator = visual.GetComponentInChildren<Animator>(true);

        if (animator == null) return;

        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        int index = rank - 1;

        if (m_rankAnimations != null && index >= 0 && index < m_rankAnimations.Length && m_rankAnimations[index] != null)
        {
            animator.runtimeAnimatorController = m_rankAnimations[index];
        }

        // 歩き・走りにならないように止まっている状態にする（澤田さんのアニメーションの値）
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Float) continue;

            if (parameter.name == "MovementSpeed" || parameter.name == "SprintBlend")
            {
                animator.SetFloat(parameter.nameHash, 0f);
            }
            else if (parameter.name == "LocomotionPlaybackRate")
            {
                animator.SetFloat(parameter.nameHash, 1f);
            }
        }

        // 全員が同じタイミングで動かないように、少しずらす
        animator.Update(Random.Range(0f, 1.5f));
    }

    //==================================================
    // 演出の流れ
    //==================================================

    IEnumerator Play()
    {
        // ① 表彰台：全体
        if (NETWORK_TRANSITION.IsPlaying)
        {
            // ゲームからのトランジション（板が通り抜ける）で表彰台を見せるので、黒からは始めない
            SetFade(0f);

            while (NETWORK_TRANSITION.IsPlaying) yield return null;
        }
        else
        {
            yield return Fade(1f, 0f);
        }
        yield return new WaitForSeconds(m_overviewTime);

        // 1位を強調（スポットライト・紙吹雪・カメラを寄せる）
        m_isWinnerTime = true;
        m_winnerStartTime = Time.time;

        if (m_spotLight != null && m_winnerModel != null)
        {
            m_spotLight.enabled = true;
            StartCoroutine(LightUp(m_spotLight, m_spotIntensity, 0.4f));
        }

        if (m_confetti != null && m_winnerModel != null)
        {
            m_confetti.transform.position = m_winnerModel.position + new Vector3(0f, 6f, 0f);
            m_confetti.Play();
        }

        yield return MoveCamera(m_winnerPoint, m_cameraMoveTime);
        yield return new WaitForSeconds(m_winnerTime);

        // 暗転
        yield return Fade(0f, 1f);

        if (m_confetti != null) m_confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // ② ③ 業務評価シート → スタンプ
        if (m_sheet != null)
        {
            int local = LocalPlayerNumber;
            ENTRY mine = m_entries.FirstOrDefault(e => e.m_playerNumber == local);
            int rank = mine.m_playerNumber > 0 ? mine.m_rank : 0;

            bool hasStats = RESULT_STATS.HasData;
            int stars = hasStats ? RESULT_STATS.Stars : m_debugStars;
            int data = hasStats ? RESULT_STATS.DataCount : m_debugData;

            m_sheet.Show(local, rank, stars, data);
            yield return Fade(1f, 0f);
            yield return m_sheet.Play();
        }

        yield return new WaitForSeconds(m_inputDelay);

        m_isFinished = true;

        if (m_sheet != null) m_sheet.ShowNextHint(true);
    }

    IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < m_fadeTime; t += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / m_fadeTime));
            yield return null;
        }

        SetFade(to);
    }

    void SetFade(float alpha)
    {
        if (m_fade == null) return;

        m_fade.color = new Color(0f, 0f, 0f, alpha);
        m_fade.raycastTarget = alpha > 0.01f;
    }

    IEnumerator MoveCamera(Transform target, float time)
    {
        if (m_camera == null || target == null) yield break;

        Vector3 startPosition = m_camera.transform.position;
        Quaternion startRotation = m_camera.transform.rotation;

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            m_camera.transform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, target.position, k),
                Quaternion.Slerp(startRotation, target.rotation, k));
            yield return null;
        }

        SetCamera(target);
    }

    void SetCamera(Transform target)
    {
        if (m_camera != null && target != null)
        {
            m_camera.transform.SetPositionAndRotation(target.position, target.rotation);
        }
    }

    static IEnumerator LightUp(Light light, float intensity, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            light.intensity = Mathf.Lerp(0f, intensity, t / time);
            yield return null;
        }

        light.intensity = intensity;
    }

    //==================================================
    // 紙吹雪（コードで作る）
    //==================================================

    void CreateConfetti()
    {
        GameObject go = new GameObject("Confetti");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        m_confetti = go.AddComponent<ParticleSystem>();
        m_confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = m_confetti.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = 4f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.startSizeZ = 1f;
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.15f;
        main.maxParticles = 600;

        Gradient colors = new Gradient();
        colors.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.35f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.33f),
                new GradientColorKey(new Color(0.3f, 0.8f, 1f), 0.66f),
                new GradientColorKey(new Color(0.5f, 1f, 0.5f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };

        var emission = m_confetti.emission;
        emission.rateOverTime = 120f;

        var shape = m_confetti.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 2.5f;

        var rotation = m_confetti.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
        rotation.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
        rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

        var noise = m_confetti.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.4f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader != null)
        {
            Material material = new Material(shader);
            material.SetFloat("_Cull", 0f); // 両面
            renderer.sharedMaterial = material;
        }
    }

    //==================================================
    // 次へ
    //==================================================

    static bool IsNextPressed()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame ||
             keyboard.numpadEnterKey.wasPressedThisFrame ||
             keyboard.spaceKey.wasPressedThisFrame))
        {
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        foreach (Gamepad pad in Gamepad.all)
        {
            if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
        }

        JoyconManager manager = JoyconManager.Instance;

        if (manager != null && manager.isActiveAndEnabled && manager.j != null)
        {
            foreach (Joycon joycon in manager.j)
            {
                if (joycon == null || joycon.state < Joycon.state_.ATTACHED) continue;

                for (int b = 0; b <= (int)Joycon.Button.SHOULDER_2; b++)
                {
                    var button = (Joycon.Button)b;

                    if (button == Joycon.Button.HOME || button == Joycon.Button.CAPTURE) continue;

                    if (joycon.GetButtonDown(button)) return true;
                }
            }
        }

        return false;
    }

    void Leave()
    {
        m_isLeaving = true;

        if (m_sheet != null) m_sheet.ShowNextHint(false);

        // 通信中：澤田さんの流れでタイトル（待機画面）へ戻る
        if (TitleLobbyFlow.Current != null && TitleLobbyFlow.Current.IsInRoom)
        {
            // タイル演出で画面を覆ってから戻る（トランジションが無ければ、そのまま戻る）
            TitleLobbyFlow flow = TitleLobbyFlow.Current;

            if (!NETWORK_TRANSITION.CoverThen(() => flow.ReturnFromResult()))
            {
                flow.ReturnFromResult();
            }
            return;
        }

        GAME_SCENE_LOADER.Load(m_fallbackSceneName);
    }
}
