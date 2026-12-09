using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Selects one of the saved BSP Beast atlases from the L2 world hour.
/// The eight UNR variants are three-hour sun-direction states, not alternative
/// brightness grades. UV1 and the Modulate2X shader stay unchanged.
/// </summary>
[ExecuteInEditMode]
public sealed class L2BspLightmapVariants : MonoBehaviour
{
    [Serializable]
    public sealed class Binding
    {
        public Material material;
        public Texture2D[] variants;
    }

    [SerializeField] private List<Binding> _bindings = new List<Binding>();
    [SerializeField] private int _appliedSlot = -1;

    public int BindingCount { get { return _bindings.Count; } }

    public static int SlotForHour(float hour)
    {
        if (float.IsNaN(hour) || float.IsInfinity(hour))
            return 0;
        float wrapped = hour % 24f;
        if (wrapped < 0f)
            wrapped += 24f;
        return Mathf.FloorToInt(wrapped / 3f + 0.5f) % 8;
    }

    public static L2BspLightmapVariants Configure(GameObject root, List<Binding> bindings)
    {
        if (root == null)
            throw new ArgumentNullException("root");
        if (bindings == null || bindings.Count == 0)
            throw new ArgumentException("At least one BSP lightmap binding is required", "bindings");

        L2BspLightmapVariants selector = root.GetComponent<L2BspLightmapVariants>();
        if (selector == null)
            selector = root.AddComponent<L2BspLightmapVariants>();
        selector._bindings = bindings;
        selector._appliedSlot = -1;
        selector.Apply();
        Debug.Log(root.name + " BSP lightmap variants materials=" + bindings.Count
            + " slots=" + bindings[0].variants.Length + " selected=" + selector._appliedSlot);
        return selector;
    }

    private void OnEnable()
    {
        _appliedSlot = -1;
        Apply();
    }

    private void Update()
    {
        Apply();
    }

    private void Apply()
    {
        WorldClock clock = WorldClock.Instance;
        if (clock == null)
            clock = FindFirstObjectByType<WorldClock>(FindObjectsInactive.Include);
        float hour = clock != null ? clock.WorldHours : 17f;
        int slot = SlotForHour(hour);
        if (slot == _appliedSlot)
            return;

        for (int i = 0; i < _bindings.Count; i++)
        {
            Binding binding = _bindings[i];
            if (binding == null || binding.material == null
                || binding.variants == null || binding.variants.Length == 0)
                continue;
            Texture2D texture = binding.variants[slot % binding.variants.Length];
            if (texture != null)
                binding.material.SetTexture("_LightMap", texture);
        }
        _appliedSlot = slot;
    }
}
