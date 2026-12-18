using System.Reflection;
using UnityEngine;

namespace Sawada.Cordex
{
    //==================================================
    // 澤田さんの NetworkTestSession に「このミニゲームを遊んでいる人が、対応する部品（運動データ）を持っているか」を聞く窓口を足す
    //
    // ・通信なしで遊ぶときは、高橋さんの MiniGameSystem が部品を調べて MiniGame.SetIsArmored を呼ぶ
    // ・通信中は、その処理が動かないので、Host がここで調べる
    //   （遊んでいる人のキャラの Inventory の部品と、MiniGameSystem の「対応する部品」を比べる）
    //
    // ※ 澤田さんのファイルは変更していない（partial class）
    //==================================================
    public sealed partial class NetworkTestSession
    {
        static readonly FieldInfo s_baseArmorField =
            typeof(MiniGameSystem).GetField("m_baseArmor", BindingFlags.Instance | BindingFlags.NonPublic);

        public bool SuzukiIsMiniGamePlayerArmored(MiniGame game)
        {
            if (game == null) return false;

            foreach (var slot in m_miniGames)
            {
                if (slot == null || slot.m_game != game || slot.m_state == null) continue;

                BaseArmorSO target = s_baseArmorField != null && slot.m_system != null
                    ? s_baseArmorField.GetValue(slot.m_system) as BaseArmorSO
                    : null;

                if (target == null) return false;
                if (!avatars.TryGetValue(slot.m_state.m_player, out GameObject avatar) || avatar == null) return false;

                Inventory inventory = avatar.GetComponentInChildren<Inventory>(true);
                if (inventory == null) return false;

                for (int i = 0; i < inventory.ArmorSlotCount; i++)
                {
                    if (inventory.TryGetArmorAt(i, out BaseArmorSO armor) && armor == target) return true;
                }

                return false;
            }

            return false;
        }
    }
}

namespace Sawada.Cordex
{
    //==================================================
    // 澤田さんの NetworkTestSession に「このミニゲームを遊んでいる人が、今着ている装備」を聞く窓口を足す
    // （釣りのミニゲームで、釣り人をその人の見た目にするため。Host でも Client でも使える）
    //==================================================
    public sealed partial class NetworkTestSession
    {
        public bool SuzukiTryGetMiniGamePlayerArmor(MiniGame game, out BaseArmorSO armor)
        {
            armor = null;

            if (game == null) return false;

            foreach (var slot in m_miniGames)
            {
                if (slot == null || slot.m_game != game || slot.m_state == null) continue;
                if (!avatars.TryGetValue(slot.m_state.m_player, out GameObject avatar) || avatar == null) return false;

                Inventory inventory = avatar.GetComponentInChildren<Inventory>(true);
                if (inventory == null) return false;

                armor = inventory.GetCurrentArmor();
                return true;
            }

            return false;
        }
    }
}

namespace Sawada.Cordex
{
    //==================================================
    // 澤田さんの NetworkTestSession に「このミニゲームを遊んでいる人のキャラ」を聞く窓口を足す
    // （高橋さんの MiniGameSystem に、遊んでいるプレイヤーを教えるため）
    //==================================================
    public sealed partial class NetworkTestSession
    {
        public GameObject SuzukiGetMiniGamePlayerAvatar(MiniGame game)
        {
            if (game == null) return null;

            foreach (var slot in m_miniGames)
            {
                if (slot == null || slot.m_game != game || slot.m_state == null) continue;

                return avatars.TryGetValue(slot.m_state.m_player, out GameObject avatar) ? avatar : null;
            }

            return null;
        }
    }
}
