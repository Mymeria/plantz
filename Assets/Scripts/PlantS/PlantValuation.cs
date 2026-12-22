using UnityEngine;

/// <summary>Desglose del valor de una planta (para mostrarlo en la UI y depurar el balance).</summary>
public readonly struct PlantValue
{
    public readonly bool Sellable;          // ¿se puede vender ahora? (viva y en fase suficiente)
    public readonly PlantPhase MinPhase;    // fase mínima de venta
    public readonly int BaseValue;          // valor base del prefab
    public readonly float HealthFactor;     // 0-1: salud / 100
    public readonly float StressFactor;     // multiplicador según el estrés
    public readonly float MarketMultiplier; // multiplicador de mercado en este instante
    public readonly int Total;              // resultado final (0 si no es vendible)

    public PlantValue(bool sellable, PlantPhase minPhase, int baseValue, float health, float stress, float market, int total)
    {
        Sellable = sellable; MinPhase = minPhase; BaseValue = baseValue;
        HealthFactor = health; StressFactor = stress; MarketMultiplier = market; Total = total;
    }
}

/// <summary>
/// Calcula cuánto vale una planta:
///
///     valor = valor base  x  salud  x  factor de estrés  x  multiplicador de mercado
///
///  - valor base: se ajusta por prefab en Plant > Sell > Base Value.
///  - salud:      salud / 100 (una planta muerta no vale nada).
///  - estrés:     la curva de PlantSellSettings convierte el estrés en un multiplicador.
///  - mercado:    valor simulado que fluctúa con el tiempo (MarketSimulator).
/// </summary>
public static class PlantValuation
{
    public static bool TryGetSalePrice(Plant plant, out int price)
    {
        PlantSellSettings cfg = plant.SellSettings;
        if (!CanSell(plant.IsDead, plant.CurrentPhase, cfg))
        {
            price = 0;
            return false;
        }

        price = Evaluate(plant.GetSnapshot(), cfg).Total;
        return true;
    }

    private static bool CanSell(bool dead, PlantPhase phase, PlantSellSettings cfg) =>
        !dead && (int)phase >= (int)cfg.minSellPhase;

    public static PlantValue Evaluate(Plant plant) => Evaluate(plant.GetSnapshot(), plant.SellSettings);

    public static PlantValue Evaluate(PlantSnapshot s, PlantSellSettings cfg)
    {

        float health = Mathf.Clamp01(s.Health / 100f);
        float stress = cfg.EvaluateStress(s.Stress / 100f);
        float market = MarketSimulator.CurrentMultiplier;

        bool sellable = CanSell(s.IsDead, s.Phase, cfg);
        int total = sellable
            ? Mathf.Max(0, Mathf.RoundToInt(cfg.baseValue * health * stress * market))
            : 0;

        return new PlantValue(sellable, cfg.minSellPhase, cfg.baseValue, health, stress, market, total);
    }
}
