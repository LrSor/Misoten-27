using System.Collections;
using UnityEngine;

//==================================================
// 「漂流サルベージ」の釣り人を、遊んでいる人のキャラにする
//
// ・ミニゲームが始まったら、遊んでいる人のキャラの見た目（今着ている装備も）をコピーして、
//   防波堤の上（仮の釣り人の場所）に立たせる。終わったら消す
// ・見た目だけのコピーなので、本物のキャラ（澤田さんの通信で動いているもの）には影響しない
// ・アニメーションは待機（竿を構えるポーズができたら差し替える）
// ・仮の釣り人（このオブジェクトの見た目）は隠す
//
// 作り方はリザルトの表彰台（RESULT_SCREEN）と同じ
//==================================================
public class SALVAGE_ANGLER : MonoBehaviour
{
    [Header("キャラ")]
    [Tooltip("ON：釣り人（遊んでいる人のプレイヤー）を出す。OFF：出さない")]
    [SerializeField] private bool m_showPlayer = false;

    [Tooltip("プレイヤーのプレハブ（Player_ver3）")]
    [SerializeField] private GameObject m_playerModelPrefab;

    [Tooltip("プレハブの中の、見た目の場所")]
    [SerializeField] private string m_modelPath = "PlayerBody/Model";

    [SerializeField] private float m_modelScale = 1f;

    [Header("立つ場所")]
    [Tooltip("竿の根元。ここを基準に、竿を持てる位置に立たせる（空欄なら下の「足元の位置」）")]
    [SerializeField] private Transform m_rodPivot;

    [Tooltip("竿の根元から見た、立つ位置のずれ（横・奥。m）。キャラの右手が竿の根元に来るくらい")]
    [SerializeField] private Vector2 m_offsetFromRod = new Vector2(-0.35f, -0.3f);

    [Tooltip("足場（防波堤）の見た目。この上面にキャラの足を合わせる")]
    [SerializeField] private Renderer m_ground;

    [Tooltip("竿の根元が無いときの足元の位置（このオブジェクトの親から見た位置）")]
    [SerializeField] private Vector3 m_standPosition = new Vector3(-0.4f, 1.5f, -1.3f);

    [Tooltip("向き（度）。0 で海（奥）を向く")]
    [SerializeField] private float m_yaw = 0f;

    [Tooltip("ポーズ（Animator Controller）。空欄ならプレイヤーのまま（待機）")]
    [SerializeField] private RuntimeAnimatorController m_poseAnimation;

    private GameObject m_model;
    private Transform m_pose;

    void Awake()
    {
        // 仮の見た目はいつも隠す（釣り人を出さないときも、仮の形は出さない）
        foreach (Renderer renderer in GetComponents<Renderer>()) renderer.enabled = false;
    }

    // 釣り人を出す（armor：今着ている装備。null ならプレイヤーのまま）
    public void Show(BaseArmorSO armor)
    {
        Hide();

        if (!m_showPlayer || m_playerModelPrefab == null) return;

        m_model = new GameObject("Angler（遊んでいる人）");
        m_model.transform.SetParent(transform.parent, false);
        m_model.transform.localPosition = m_standPosition;
        m_model.transform.localRotation = Quaternion.Euler(0f, m_yaw, 0f);
        m_model.transform.localScale = Vector3.one;
        m_model.transform.position = GetStandPosition();

        GameObject visual = CreatePlayerVisual();
        visual.transform.SetParent(m_model.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one * m_modelScale;
        visual.SetActive(true);

        m_pose = visual.transform;

        SetupAnimator(visual);

        if (armor != null) ApplyArmor(visual.transform, armor);

        ApplyLayer();

        StartCoroutine(GroundLater());
    }

    [Header("見た目")]
    [Tooltip("ON：物の裏で透けて見える表示（青いシルエット）を釣り人には使わない")]
    [SerializeField] private bool m_hideSeeThrough = true;

    [Tooltip("透ける表示を使わないときのレイヤー（0 = Default）")]
    [SerializeField] private int m_anglerLayer = 0;

    // 釣り人の見た目のレイヤーを変える（透けて見える青いシルエットを出さない）
    void ApplyLayer()
    {
        if (!m_hideSeeThrough || m_model == null) return;

        foreach (Transform t in m_model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = m_anglerLayer;
        }

        // 装備の見た目は、澤田さんの AutoRigSlot がときどき Player レイヤーに戻すので、毎フレーム戻し直す
        SALVAGE_ANGLER_LAYER keeper = m_model.GetComponent<SALVAGE_ANGLER_LAYER>();
        if (keeper == null) keeper = m_model.AddComponent<SALVAGE_ANGLER_LAYER>();
        keeper.m_layer = m_anglerLayer;
    }

    // 立つ位置（ワールド座標）：竿の根元の少し左後ろ、足場の上
    Vector3 GetStandPosition()
    {
        Transform parent = transform.parent;
        Vector3 position = parent != null ? parent.TransformPoint(m_standPosition) : m_standPosition;

        if (m_rodPivot != null)
        {
            Vector3 offset = new Vector3(m_offsetFromRod.x, 0f, m_offsetFromRod.y);
            position = m_rodPivot.position + (parent != null ? parent.TransformVector(offset) : offset);
            position.y = m_rodPivot.position.y - 1.2f;
        }

        if (m_ground != null)
        {
            position.y = m_ground.bounds.max.y;
        }

        return position;
    }

    // 待機アニメーションで見た目の位置がずれないように、毎フレーム決めた位置に戻す
    private Vector3 m_poseBase;
    private bool m_hasPoseBase;

    void LateUpdate()
    {
        if (m_pose == null || !m_hasPoseBase) return;

        m_pose.localPosition = m_poseBase;
        m_pose.localRotation = Quaternion.identity;
    }

    public void Hide()
    {
        StopAllCoroutines();

        if (m_model != null)
        {
            Destroy(m_model);
            m_model = null;
            m_pose = null;
        }

        m_hasPoseBase = false;
    }

    void OnDestroy()
    {
        Hide();
    }

    //==================================================
    // 見た目を作る（RESULT_SCREEN と同じ）
    //==================================================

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

    // 装備の見た目にする（TemporaryOutfit の中身を入れ替える）
    static void ApplyArmor(Transform visual, BaseArmorSO armor)
    {
        Transform outfit = FindDeep(visual, "TemporaryOutfit");

        if (outfit == null) return;

        for (int i = outfit.childCount - 1; i >= 0; i--)
        {
            Transform child = outfit.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        if (armor.m_temporaryOutfit != null)
        {
            foreach (GameObject part in armor.m_temporaryOutfit)
            {
                if (part != null) Instantiate(part, outfit, false);
            }
        }

        var slot = outfit.GetComponent<Sawada.Cordex.AutoRigSlot>();

        if (slot != null) slot.Synchronize();
    }

    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name) return child;
        }

        return null;
    }

    // 待機アニメーションにする（歩き・走りにならないように止まっている状態にする）
    void SetupAnimator(GameObject visual)
    {
        Animator animator = visual.GetComponentInChildren<Animator>(true);

        if (animator == null) return;

        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (m_poseAnimation != null) animator.runtimeAnimatorController = m_poseAnimation;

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
    }

    // 服が骨に付くのは 1～2 フレーム後なので、少し待ってから足元を防波堤の上に合わせる
    IEnumerator GroundLater()
    {
        yield return null;
        Ground();
        yield return null;
        yield return null;
        Ground();
    }

    void Ground()
    {
        if (m_model == null || m_pose == null) return;

        // いったん元の位置に戻してから測る
        m_pose.localPosition = Vector3.zero;
        m_pose.localRotation = Quaternion.identity;

        bool hasBounds = false;
        Bounds bounds = default;

        foreach (Renderer r in m_pose.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;

            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!hasBounds) return;

        // 足元を足場の上に、体の真ん中を立つ位置に合わせる（見た目がプレハブの中でずれていても合うように）
        Vector3 target = m_model.transform.position;
        m_pose.position += new Vector3(target.x - bounds.center.x, target.y - bounds.min.y, target.z - bounds.center.z);

        Debug.Log("SALVAGE_ANGLER：釣り人を " + target + " に立たせました（見た目の大きさ " + bounds.size + "）");

        m_poseBase = m_pose.localPosition;
        m_hasPoseBase = true;
    }
}
