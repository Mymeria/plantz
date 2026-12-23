using UnityEngine;

/// <summary>Formato de texto compartido por los paneles de información (antes estaba copiado en cada uno).</summary>
public static class PlantInfoFormat
{
    /// <summary>Segundos a formato mm:ss.</summary>
    public static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    public const float HealthyThreshold = 70f;
    public const float WeakThreshold = 40f;

    /// <summary>Etiqueta de salud con color (rich text de TextMeshPro).</summary>
    public static string HealthLabel(float health, bool dead)
    {
        if (dead) return "<color=#74534A>Marchita</color>";
        if (health >= HealthyThreshold) return "<color=#306538>Sana</color>";
        if (health >= WeakThreshold) return "<color=#925C0C>Débil</color>";
        return "<color=#9B3020>Crítica</color>";
    }

    /// <summary>Etiqueta de estrés con color (más estrés = peor).</summary>
    public static string StressLabel(float stress)
    {
        if (stress < 25f) return "<color=#306538>Tranquila</color>";
        if (stress < 50f) return "<color=#925C0C>Algo estresada</color>";
        if (stress < 75f) return "<color=#994314>Estresada</color>";
        return "<color=#9B3020>Muy estresada</color>";
    }
}
