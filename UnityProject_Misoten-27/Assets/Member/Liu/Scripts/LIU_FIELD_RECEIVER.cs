using System.Collections.Generic;
using UnityEngine;

// Each player's navigation view keeps its own discovery state for this spawn.
[DisallowMultipleComponent]
public sealed class LIU_FIELD_RECEIVER : MonoBehaviour
{
    private static readonly HashSet<LIU_FIELD_RECEIVER> g_receivers = new HashSet<LIU_FIELD_RECEIVER>();
    public static IReadOnlyCollection<LIU_FIELD_RECEIVER> ActiveReceivers => g_receivers;

    private Part m_part;
    private Renderer m_visual;
    public Vector3 VisualCenter => m_visual == null ? transform.position : m_visual.bounds.center;
    public int ItemId { private get; set; }
    public int Generation { get; private set; }

    private void Awake()
    {
        m_part = GetComponent<Part>();
        if (m_part != null) m_visual = GetComponentInChildren<Renderer>();
    }

    private void OnEnable()
    {
        Generation++;
        g_receivers.Add(this);
        if (m_part != null) Part.OnPartPickedUp += HandlePickup;
    }

    private void OnDisable()
    {
        g_receivers.Remove(this);
        if (m_part != null) Part.OnPartPickedUp -= HandlePickup;
    }

    private void HandlePickup(Part part)
    {
        if (part == m_part) g_receivers.Remove(this);
    }

    public int GetItemId(LIU_NAVIGATION_CATALOG catalog)
    {
        return m_part == null ? ItemId : catalog.FindItemId(m_part.Data);
    }
}
