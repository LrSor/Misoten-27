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
    [Tooltip("プレイヤーのプレハブ（Player_ver3）")]
    [SerializeField] private GameObject m_playerModelPrefab;

    [Tooltip("プレハブの中の、見た目の場所")]
    [SerializeField] private string m_modelPath = "PlayerBody/Model";

    [SerializeField] private float m_modelScale = 1f;

    [Header("立つ場所（このオブジェクトの親から見た位置）")]
    [Tooltip("足元の位置。Y は防波堤の上の高さ")]
    [SerializeField] private Vector3 m_standPosition = new Vector3(-0.4f, 1.5f, -1.3f);

    [Tooltip("向き（度）。0 で海（奥）を向く")]
    [SerializeField] private float m_yaw = 0f;

    [Tooltip("ポーズ（Animator Controller）。空欄ならプレイヤーのまま（待機）")]
    [SerializeField] private RuntimeAnimatorController m_poseAnimation;

    private GameObject m_model;
    private Transform m_pose;

    void Awake()
    {
        if (m_playerModelPrefab != null)
        {
            foreach (Renderer renderer in GetComponents<Renderer>()) renderer.enabled = false;
        }
    }

    // 釣り人を出す（armor：今着ている装備。null ならプレイヤーのまま）
    public void Show(BaseArmorSO armor)
    {
        Hide();

        if (m_playerModelPrefab == null) return;

        m_model = new GameObject("Angler（遊んでいる人）");
        m_model.transform.SetParent(transform.parent, false);
        m_model.transform.localPosition = m_standPosition;
        m_model.transform.localRotation = Quaternion.Euler(0f, m_yaw, 0f);
        m_model.transform.localScale = Vector3.one;

        GameObject visual = CreatePlayerVisual();
        visual.transform.SetParent(m_model.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one * m_modelScale;
        visual.SetActive(true);

        m_pose = visual.transform;

        SetupAnimator(visual);

        if (armor != null) ApplyArmor(visual.transform, armor);

        StartCoroutine(GroundLater());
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

        bool hasBounds = false;
        Bounds bounds = default;

        foreach (Renderer r in m_pose.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;

            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!hasBounds) return;

        m_pose.position += new Vector3(0f, m_model.transform.position.y - bounds.min.y, 0f);
    }
}
