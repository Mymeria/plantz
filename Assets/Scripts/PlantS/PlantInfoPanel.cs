using TMPro;
using UnityEngine;

/// <summary>
/// Panel de UI fijo que muestra el estado de UNA planta (útil para la comparación lado a lado).
/// Solo lectura: lee un PlantSnapshot y nunca modifica la planta.
/// </summary>
public class PlantInfoPanel : MonoBehaviour
{
    [SerializeField] private Plant plant;
    [SerializeField] private TMP_Text infoText;
    [Tooltip("Título opcional que se muestra arriba (ej. 'Cultivo convencional').")]
    [SerializeField] private string title = "";

    /// <summary>Permite cambiar de planta en tiempo de ejecución.</summary>
    public void SetPlant(Plant newPlant) => plant = newPlant;

    private void Update()
    {
        if (plant == null || infoText == null) return;

        PlantSnapshot s = plant.GetSnapshot();
        string header = string.IsNullOrEmpty(title) ? "" : $"<size=120%><b>{title}</b></size>\n";

        infoText.text = header +
            $"<b>Fase:</b> {s.PhaseName} ({(int)s.Phase + 1}/5)\n" +
            $"<b>Tiempo de vida:</b> {PlantInfoFormat.FormatTime(s.LifetimeSeconds)}\n" +
            $"<b>Altura:</b> {s.HeightCm:0.0} cm\n" +
            $"<b>Fertilizante:</b> {(s.FertilizerActive ? "Activo" : "No")} (aplicado {s.FertilizerCount} veces)\n" +
            $"<b>Gel:</b> {(s.GelActive ? "Activo" : "No")} (aplicado {s.GelCount} veces)\n" +
            $"<b>Salud:</b> {s.Health:0}%  {PlantInfoFormat.HealthLabel(s.Health, s.IsDead)}\n" +
            $"<b>Estrés:</b> {s.Stress:0}%  {PlantInfoFormat.StressLabel(s.Stress)}";
    }
}
