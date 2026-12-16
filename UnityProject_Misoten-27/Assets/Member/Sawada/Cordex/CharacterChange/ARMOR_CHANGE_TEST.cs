using UnityEngine;
using UnityEngine.InputSystem;

namespace Sawada.Cordex
{
    [RequireComponent(typeof(CharacterAmorController))]
    public sealed class ARMOR_CHANGE_TEST : MonoBehaviour
    {
        [SerializeField] private Inventory m_inventory;
        [SerializeField] private ParticleSystem m_effect;
        private CharacterAmorController m_controller;

        private void Awake()
        {
            m_controller = GetComponent<CharacterAmorController>();
            // 初期装備は通知を購読する前に反映する。
            m_controller.FitArmor(m_inventory.GetCurrentArmor());
        }

        private void OnEnable() => m_controller.ArmorApplied += PlayEffect;
        private void OnDisable() => m_controller.ArmorApplied -= PlayEffect;

        private void Update()
        {
            // 左右キーによる切り替えは Inventory が担当する。
            if (Keyboard.current?.spaceKey.wasPressedThisFrame == true)
                m_controller.FitArmor(m_inventory.GetCurrentArmor());
        }

        private void PlayEffect()
        {
            m_effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            m_effect.Play(true);
        }
    }
}
