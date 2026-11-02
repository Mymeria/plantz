/// <summary>
/// Tipos de herramienta/insumo del juego. Se usa en la economía (precios), en el controlador
/// de herramientas y en los botones de la UI. (Water se añadió al final para no alterar los valores guardados.)
/// </summary>
public enum ToolType
{
    None = 0,
    Fertilizer = 1, // abono
    Gel = 2,        // hidrogel
    Shovel = 3,     // pala (retira plantas)
    Water = 4       // regadera
}
