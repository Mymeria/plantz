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

    /// <summary>Etiqueta de salud con color (rich text de TextMeshPro).</summary>
    public static string HealthLabel(float health, bool dead)
    {
        if (dead) return "<color=#9E9E9E>Marchita</color>";
        if (health >= 70f) return "<color=#4CAF50>Sana</color>";
        if (health >= 40f) return "<color=#FFC107>Débil</color>";
        return "<color=#F44336>Crítica</color>";
    }

    /// <summary>Etiqueta de estrés con color (más estrés = peor).</summary>
    public static string StressLabel(float stress)
    {
        if (stress < 25f) return "<color=#4CAF50>Tranquila</color>";
        if (stress < 50f) return "<color=#FFC107>Algo estresada</color>";
        if (stress < 75f) return "<color=#FF9800>Estresada</color>";
        return "<color=#F44336>Muy estresada</color>";
    }
}
