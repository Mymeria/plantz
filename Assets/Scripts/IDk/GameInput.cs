using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Lectura de entrada (nuevo Input System) y utilidades de puntero en UN solo lugar.
/// Antes cada script repetía las mismas comprobaciones de Mouse.current / Keyboard.current.
/// </summary>
public static class GameInput
{
    /// <summary>¿Hay un mouse conectado?</summary>
    public static bool HasPointer => Mouse.current != null;

    /// <summary>Posición del mouse en píxeles de pantalla.</summary>
    public static Vector2 PointerPosition =>
        Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

    /// <summary>Clic izquierdo pulsado en este frame.</summary>
    public static bool ClickPressed =>
        Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

    /// <summary>Tecla Escape pulsada en este frame.</summary>
    public static bool EscapePressed =>
        !GardenTutorial.Running && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

    /// <summary>Clic derecho o Escape: "soltar lo que tengo en la mano".</summary>
    public static bool CancelPressed =>
        EscapePressed || (!GardenTutorial.Running && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);

    /// <summary>¿El mouse está sobre un elemento de la UI?</summary>
    public static bool IsPointerOverUI =>
        GardenTutorial.Running ? GardenTutorial.BlocksPointer :
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    /// <summary>Rayo desde la cámara hacia el mouse.</summary>
    public static Ray PointerRay(Camera cam) => cam.ScreenPointToRay(PointerPosition);

    /// <summary>Proyecta el mouse sobre un plano horizontal a la altura indicada (el "suelo").</summary>
    public static bool TryGetGroundPoint(Camera cam, float groundHeight, out Vector3 point)
    {
        Ray ray = PointerRay(cam);
        Plane ground = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));

        if (ground.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }
}
