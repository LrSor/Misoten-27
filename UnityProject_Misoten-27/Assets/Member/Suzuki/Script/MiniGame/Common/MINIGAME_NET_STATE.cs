using UnityEngine;

//==================================================
// 通信中のミニゲームで、Host の状態（数字いくつか）を Client へ送るための道具
//
// 澤田さんの通信は、ミニゲームの「物の位置・大きさ・表示」だけを Client へ送る
// そこで、見えない物（NetworkState）の子の位置と大きさに数字を書いて送る
//   ・子 1 つにつき 6 個（位置 x, y, z ／ 大きさ x, y, z）
//     大きさには「数字 + 1」を書く（大きさ 0 を避けるため）。大きさ側の 3 個は 0 以上の数字にすること
//   ・NetworkState 自体の表示 ON/OFF で「ミニゲーム中か」を送る
//
// NetworkState は、ミニゲームの入力（SHAKE_INPUT / ROTATE_INPUT）の子に置くこと
// （その下にある物だけが送られるため）
//==================================================
public static class MINIGAME_NET_STATE
{
    public const int VALUES_PER_SLOT = 6;

    // Host：書く
    public static void Write(Transform root, bool isActive, float[] values)
    {
        if (root == null) return;

        int count = root.childCount;

        for (int i = 0; i < count; i++)
        {
            Transform slot = root.GetChild(i);
            int b = i * VALUES_PER_SLOT;

            slot.localPosition = new Vector3(Get(values, b), Get(values, b + 1), Get(values, b + 2));
            slot.localScale = new Vector3(Get(values, b + 3) + 1f, Get(values, b + 4) + 1f, Get(values, b + 5) + 1f);
            slot.localRotation = Quaternion.identity;
        }

        if (root.gameObject.activeSelf != isActive)
        {
            root.gameObject.SetActive(isActive);
        }
    }

    // Client：読む（戻り値はミニゲーム中か）
    public static bool Read(Transform root, float[] values)
    {
        if (root == null) return false;

        int count = root.childCount;

        for (int i = 0; i < count; i++)
        {
            Transform slot = root.GetChild(i);
            int b = i * VALUES_PER_SLOT;
            Vector3 p = slot.localPosition;
            Vector3 s = slot.localScale;

            Set(values, b, p.x); Set(values, b + 1, p.y); Set(values, b + 2, p.z);
            Set(values, b + 3, s.x - 1f); Set(values, b + 4, s.y - 1f); Set(values, b + 5, s.z - 1f);
        }

        return root.gameObject.activeSelf;
    }

    static float Get(float[] values, int index)
    {
        return values != null && index < values.Length ? values[index] : 0f;
    }

    static void Set(float[] values, int index, float value)
    {
        if (values != null && index < values.Length) values[index] = value;
    }

    public static float Bool(bool value)
    {
        return value ? 1f : 0f;
    }

    public static bool ToBool(float value)
    {
        return value > 0.5f;
    }
}
