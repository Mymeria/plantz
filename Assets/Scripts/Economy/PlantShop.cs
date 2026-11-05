using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lógica de la tienda: qué plantas se pueden vender, cuánto valen y cómo se venden.
/// Es estática y SIN interfaz, así la puede usar cualquier "punto de venta": la ventana de tienda,
/// un botón, un objeto de la escena, etc.
/// Solo se venden las plantas SEMBRADAS en un huerto (las registradas en un GardenZone).
/// </summary>
public static class PlantShop
{
    // Lista reutilizable para no crear basura cada vez que se consulta.
    private static readonly List<Plant> Buffer = new List<Plant>();

    /// <summary>Recoge las plantas vendibles de todos los huertos. (Devuelve una lista compartida: no la guardes.)</summary>
    public static List<Plant> CollectSellable()
    {
        Buffer.Clear();
        foreach (GardenZone zone in GardenZone.All)
        {
            IReadOnlyList<Plant> plants = zone.Plants;
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                if (p != null && PlantValuation.Evaluate(p).Sellable) Buffer.Add(p);
            }
        }
        return Buffer;
    }

    /// <summary>Cuántas plantas hay listas para vender y cuánto valdrían en total ahora mismo.</summary>
    public static int EstimateTotal(out int count)
    {
        List<Plant> sellable = CollectSellable();
        count = sellable.Count;

        int total = 0;
        foreach (Plant p in sellable) total += PlantValuation.Evaluate(p).Total;
        return total;
    }

    /// <summary>Vende TODAS las plantas vendibles. Devuelve el dinero ganado.</summary>
    public static int SellAll()
    {
        List<Plant> sellable = CollectSellable();
        if (sellable.Count == 0)
        {
            GameEconomy.Announce("No tienes plantas listas para vender.");
            return 0;
        }

        int count = sellable.Count;
        int total = 0;

        // Primero se suma todo al precio actual y luego se destruyen.
        foreach (Plant p in sellable) total += PlantValuation.Evaluate(p).Total;
        foreach (Plant p in sellable) Object.Destroy(p.gameObject); // el huerto libera su espacio solo

        GameEconomy.AddMoney(total);
        MarketSimulator.RegisterSale(count); // vender mucho presiona el precio a la baja
        GameEconomy.Announce($"Vendiste {count} planta(s) por {GameEconomy.FormatMoney(total)}.");
        return total;
    }

    /// <summary>Vende UNA planta (si es vendible). Devuelve true si se vendió.</summary>
    public static bool SellPlant(Plant plant)
    {
        if (plant == null) return false;

        PlantValue value = PlantValuation.Evaluate(plant);
        if (!value.Sellable)
        {
            GameEconomy.Announce("Esta planta todavía no se puede vender.");
            return false;
        }

        Object.Destroy(plant.gameObject);
        GameEconomy.AddMoney(value.Total);
        MarketSimulator.RegisterSale(1);
        GameEconomy.Announce($"Vendiste la planta por {GameEconomy.FormatMoney(value.Total)}.");
        return true;
    }
}
