using UnityEngine;

/// <summary>Algo que el jugador puede "tener en la mano" (una plántula, una herramienta...).</summary>
public interface IHandHolder
{
    /// <summary>Se llama cuando otro sistema toma la mano: debe soltar lo que sostenía.</summary>
    void ReleaseHand();
}

/// <summary>
/// Coordina la "mano" del jugador: solo UN sistema puede sostener algo a la vez.
/// Reemplaza las referencias cruzadas que había entre el sembrador, las herramientas y el selector
/// (cada uno tenía que conocer a los demás). Ahora solo hablan con PlayerHand.
/// </summary>
public static class PlayerHand
{
    private static IHandHolder _holder;
    private static int _lastActionFrame = -1;

    /// <summary>¿Hay algo en la mano?</summary>
    public static bool IsBusy => _holder != null;

    /// <summary>¿Se actuó en este frame? (evita que el mismo clic también seleccione una planta).</summary>
    public static bool ActedThisFrame => _lastActionFrame == Time.frameCount;

    /// <summary>Mientras sea true, el selector de plantas no debe reaccionar a los clics.</summary>
    public static bool BlocksSelection => IsBusy || ActedThisFrame;

    /// <summary>Toma la mano. Si otro sistema la tenía, lo obliga a soltar.</summary>
    public static void Take(IHandHolder holder)
    {
        IHandHolder previous = _holder;
        _holder = holder;
        if (previous != null && !ReferenceEquals(previous, holder)) previous.ReleaseHand();
    }

    /// <summary>Suelta la mano (solo si quien llama es quien la tenía).</summary>
    public static void Drop(IHandHolder holder)
    {
        if (ReferenceEquals(_holder, holder)) _holder = null;
    }

    /// <summary>Marca que en este frame se hizo una acción (sembrar, usar herramienta...).</summary>
    public static void MarkAction() => _lastActionFrame = Time.frameCount;

    // Con "Enter Play Mode Options" (sin recargar dominio) los estáticos conservarían su valor entre partidas.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _holder = null;
        _lastActionFrame = -1;
    }
}
