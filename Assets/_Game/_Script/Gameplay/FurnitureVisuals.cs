using System.Collections.Generic;
using UnityEngine;

public class FurnitureVisuals : MonoBehaviour
{
    [Header("Visual Feedback")]
    [Tooltip("Màu hiển thị khi không thể đặt xuống (bị lấp)")]
    public Color invalidColor = new Color(1f, 0f, 0f, 0.5f);

    private Renderer[] renderers;
    private Dictionary<Renderer, Color[]> originalColors = new Dictionary<Renderer, Color[]>();

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        foreach (var rend in renderers)
        {
            Color[] colors = new Color[rend.materials.Length];
            for (int i = 0; i < rend.materials.Length; i++)
            {
                if (rend.materials[i].HasProperty("_Color"))
                    colors[i] = rend.materials[i].color;
            }
            originalColors.Add(rend, colors);
        }
    }

    public void SetInvalidColor()
    {
        foreach (var rend in renderers)
        {
            foreach (var mat in rend.materials)
            {
                if (mat.HasProperty("_Color"))
                    mat.color = invalidColor;
            }
        }
    }

    public void RestoreOriginalColors()
    {
        foreach (var rend in renderers)
        {
            if (originalColors.TryGetValue(rend, out Color[] colors))
            {
                for (int i = 0; i < rend.materials.Length; i++)
                {
                    if (rend.materials[i].HasProperty("_Color"))
                        rend.materials[i].color = colors[i];
                }
            }
        }
    }
}
