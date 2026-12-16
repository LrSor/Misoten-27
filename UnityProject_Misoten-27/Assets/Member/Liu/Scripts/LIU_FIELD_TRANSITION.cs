using System.Collections;
using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(LIU_TILE_TRANSITION))]
public sealed class LIU_FIELD_TRANSITION : MonoBehaviour
{
    [SerializeField] private Canvas m_fieldCanvas;
    [SerializeField] private string m_resultScene = "LiuResultScene";
    [SerializeField, Min(0f)] private float m_finishSeconds = 1f;

    private IEnumerator Start()
    {
        // タイトルから入った時だけ、タイルが消えるまで 3・2・1 を待たせる。
        // フィールド単体でのテストでは時間切れになっても自動遷移しない。
        if (!LIU_TILE_TRANSITION.IsPlaying) yield break;

        CODEX_FIELD_HUD hud = m_fieldCanvas.GetComponentInChildren<CODEX_FIELD_HUD>();
        if (hud == null)
        {
            Debug.LogError("[Liu] Field Canvas に HUD がありません。", this);
            yield break;
        }

        hud.enabled = false;
        while (LIU_TILE_TRANSITION.IsPlaying) yield return null;
        hud.enabled = true;

        while (!hud.HasEnded) yield return null;
        yield return new WaitForSecondsRealtime(m_finishSeconds);
        ShowPodium();
    }

#if UNITY_EDITOR
    // 練習中も 180 秒を待たずに終了演出を確認できる。
    private void Update()
    {
        if (Keyboard.current?.f8Key.wasPressedThisFrame == true) ShowPodium();
    }
#endif

    public void ShowPodium()
    {
        if (!LIU_TILE_TRANSITION.IsPlaying)
            GetComponent<LIU_TILE_TRANSITION>().LoadScene(m_resultScene);
    }
}
