using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un objeto 3D que el jugador "sostiene" con el mouse (plántula o herramienta):
/// se crea sin colliders (para no estorbar a los raycasts) y se tiñe de verde/rojo según
/// si se puede usar en el punto actual. Antes esta lógica estaba duplicada en el sembrador y en las herramientas.
/// </summary>
public class HeldItem
{
    private readonly Renderer[] _renderers;
    private readonly List<Collider> _disabledColliders = new List<Collider>();
    private readonly Color _validColor;
    private readonly Color _invalidColor;
    private int _state = -1; // -1 sin tinte, 0 inválido, 1 válido

    /// <summary>El GameObject sostenido (null una vez destruido o entregado).</summary>
    public GameObject Instance { get; private set; }

    public HeldItem(GameObject prefab, Vector3 position, Quaternion rotation, Color validColor, Color invalidColor)
    {
        _validColor = validColor;
        _invalidColor = invalidColor;

        Instance = Object.Instantiate(prefab, position, rotation);

        // Sin colliders mientras se sostiene (recordamos cuáles estaban activos para devolverlos después).
        foreach (Collider c in Instance.GetComponentsInChildren<Collider>(true))
        {
            if (!c.enabled) continue;
            c.enabled = false;
            _disabledColliders.Add(c);
        }

        _renderers = RendererTint.Collect(Instance);
    }

    /// <summary>Tiñe de verde (válido) o rojo (inválido). Solo trabaja si el estado cambió.</summary>
    public void SetValid(bool valid)
    {
        int state = valid ? 1 : 0;
        if (state == _state) return;
        _state = state;
        RendererTint.Apply(_renderers, valid ? _validColor : _invalidColor);
    }

    /// <summary>Quita el tinte de previsualización.</summary>
    public void ClearTint()
    {
        RendererTint.Clear(_renderers);
        _state = -1;
    }

    /// <summary>
    /// Entrega el objeto a otro sistema: quita el tinte, devuelve sus colliders y deja de gestionarlo.
    /// (Lo usa el sembrador: la plántula sostenida se convierte en la planta sembrada.)
    /// </summary>
    public GameObject Release()
    {
        ClearTint();
        foreach (Collider c in _disabledColliders)
            if (c != null) c.enabled = true;

        GameObject result = Instance;
        Instance = null;
        return result;
    }

    /// <summary>Destruye el objeto sostenido.</summary>
    public void Destroy()
    {
        if (Instance != null) Object.Destroy(Instance);
        Instance = null;
    }
}
