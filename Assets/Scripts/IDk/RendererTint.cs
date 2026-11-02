using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Teñir / destiñir renderers con MaterialPropertyBlock (no duplica materiales).
/// Antes este código estaba copiado en Plant, en el sembrador y en las herramientas.
/// </summary>
public static class RendererTint
{
    private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    /// <summary>Aplica un color a todos los renderers indicados.</summary>
    public static void Apply(Renderer[] renderers, Color color)
    {
        if (renderers == null) return;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(Block);
            Block.SetColor(BaseColorId, color);
            Block.SetColor(ColorId, color);
            r.SetPropertyBlock(Block);
        }
    }

    /// <summary>Quita el tinte: los renderers vuelven a su material original.</summary>
    public static void Clear(Renderer[] renderers)
    {
        if (renderers == null) return;
        foreach (Renderer r in renderers)
            if (r != null) r.SetPropertyBlock(null);
    }

    /// <summary>Recoge los renderers de un objeto (incluidos los inactivos), SIN los de partículas.</summary>
    public static Renderer[] Collect(GameObject root)
    {
        var list = new List<Renderer>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer)) list.Add(r);
        return list.ToArray();
    }
}
