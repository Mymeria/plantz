using System;
using UnityEngine;

/// <summary>
/// Ajustes de venta de un tipo de planta. Viven en el prefab (campo 'Sell' del componente Plant),
/// así cada cultivo (lechuga, tomate...) puede tener su propio valor base.
///
/// Valor de venta = Valor base  x  Salud (0-1)  x  Factor de estrés  x  Multiplicador de mercado
/// </summary>
[Serializable]
public class PlantSellSettings
{
    [Tooltip("VALOR BASE: lo que vale una planta perfecta (salud 100%, sin estrés) con el mercado en 1.00. " +
             "Es la perilla principal para nivelar la economía.")]
    [Min(0)] public int baseValue = 100;

    [Tooltip("Fase mínima para poder venderla (evita vender retoños al precio de una planta adulta).")]
    public PlantPhase minSellPhase = PlantPhase.Full;

    [Tooltip("Cómo afecta el estrés al valor. Eje X = estrés (0 = sin estrés, 1 = estrés máximo), " +
             "eje Y = multiplicador del valor. Por defecto: menos estrés = más valor.")]
    public AnimationCurve stressCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.1f);

    /// <summary>Multiplicador de valor para un estrés dado (0-1). Nunca negativo.</summary>
    public float EvaluateStress(float stress01)
    {
        return Mathf.Max(0f, stressCurve.Evaluate(Mathf.Clamp01(stress01)));
    }
}
