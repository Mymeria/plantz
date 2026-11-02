using TMPro;
using UnityEngine;

/// <summary>
/// Panel de UI que muestra el estado de UNA planta:
/// fase, tiempo de vida, altura, fertilizante, gel y salud.
/// Lee un PlantSnapshot: nunca modifica la planta (solo lectura).
/// Ponlo en un objeto del Canvas; puedes tener uno por planta.
/// </summary>
public class PlantInfoPanel : MonoBehaviour
{
    [SerializeField] private Plant plant;
    [SerializeField] private TMP_Text infoText;

    [Tooltip("Título opcional que se muestra arriba (ej. 'Cultivo convencional').")]
    [SerializeField] private string title = "";

    /// <summary>Permite cambiar de planta en tiempo de ejecución (ej. al hacer clic en otra).</summary>
    public void SetPlant(Plant newPlant) => plant = newPlant;

    private void Update()
    {
        if (plant == null || infoText == null) return;

        PlantSnapshot s = plant.GetSnapshot();

        string header = string.IsNullOrEmpty(title) ? "" : $"<size=120%><b>{title}</b></size>\n";

        infoText.text = header +
            $"<b>Fase:</b> {s.PhaseName} ({(int)s.Phase + 1}/5)\n" +
            $"<b>Tiempo de vida:</b> {FormatTime(s.LifetimeSeconds)}\n" +
            $"<b>Altura:</b> {s.HeightCm:0.0} cm\n" +
            $"<b>Fertilizante:</b> {(s.FertilizerActive ? "Activo" : "No")} (aplicado {s.FertilizerCount} veces)\n" +
            $"<b>Gel:</b> {(s.GelActive ? "Activo" : "No")} (aplicado {s.GelCount} veces)\n" +
            $"<b>Salud:</b> {s.Health:0}% - {HealthLabel(s.Health, s.IsDead)}";
    }

    /// <summary>Convierte segundos a formato mm:ss.</summary>
    private static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    /// <summary>Texto descriptivo del nivel de salud.</summary>
    private static string HealthLabel(float health, bool dead)
    {
        if (dead) return "Marchita";
        if (health >= 70f) return "Sana";
        if (health >= 40f) return "Débil";
        return "Crítica";
    }
}
