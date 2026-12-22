using UnityEngine;
using UnityEngine.InputSystem; // Nuevo Input System (paquete com.unity.inputsystem)

/// <summary>
/// Cámara cenital (vista desde arriba) que se desplaza con WASD / flechas.
///  - WASD o flechas: panear por el plano XZ.
///  - Shift:          mover más rápido.
///  - Rueda del mouse: zoom (altura en perspectiva, tamaño en ortográfica).
/// Funciona con cámara Perspective u Orthographic.
/// Ponlo en la Main Camera. Se recomienda inclinación entre 60° y 90° en X.
/// Usa el NUEVO Input System leyendo directamente teclado y mouse (no necesita un asset de Input Actions).
/// </summary>
[RequireComponent(typeof(Camera))]
public class TopDownCameraController : MonoBehaviour
{
    [Header("Movimiento (WASD / flechas)")]
    [Tooltip("Velocidad base en unidades por segundo.")]
    [SerializeField, Min(0f)] private float moveSpeed = 12f;
    [Tooltip("Multiplicador al mantener Shift.")]
    [SerializeField, Min(1f)] private float fastMultiplier = 2f;
    [Tooltip("Suavizado: más alto = más 'flotante', más bajo = más directo.")]
    [SerializeField, Min(0.01f)] private float smoothTime = 0.1f;
    [Tooltip("Si está activo, la cámara se mueve más lento al acercarse y más rápido al alejarse.")]
    [SerializeField] private bool scalePanWithZoom = true;
    [Tooltip("Si está activo, la cámara se puede mover aunque el juego esté en pausa.")]
    [SerializeField] private bool moveWhilePaused = false;

    [Header("Zoom (rueda del mouse)")]
    [SerializeField] private bool enableZoom = true;
    [SerializeField, Min(0.1f)] private float zoomSpeed = 4f;
    [Tooltip("Zoom mínimo: altura Y (perspectiva) o Orthographic Size (ortográfica).")]
    [SerializeField, Min(0.1f)] private float minZoom = 5f;
    [SerializeField, Min(0.1f)] private float maxZoom = 30f;

    [Header("Límites del mapa (plano XZ)")]
    [SerializeField] private bool useBounds = true;
    [SerializeField] private Vector2 boundsMin = new Vector2(-20f, -20f);
    [SerializeField] private Vector2 boundsMax = new Vector2(20f, 20f);

    private Camera _cam;
    private Vector3 _targetPosition;   // posición deseada (el objeto se acerca suavemente a ella)
    private Vector3 _velocity;         // usada internamente por SmoothDamp
    private float _targetZoom;
    private float _zoomVelocity;
    private Quaternion _yawRotation;   // solo la rotación horizontal de la cámara

    /// <summary>Valor de zoom actual según el tipo de cámara.</summary>
    private float CurrentZoom => _cam.orthographic ? _cam.orthographicSize : transform.position.y;

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        _targetPosition = transform.position;

        // Guardamos solo el giro horizontal (yaw): así "W" siempre es "hacia arriba en pantalla",
        // aunque la cámara mire casi recto hacia abajo (evita problemas de gimbal).
        _yawRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        _targetZoom = Mathf.Clamp(CurrentZoom, minZoom, maxZoom);
    }

    private void LateUpdate()
    {
        // Con el juego en pausa (Time.timeScale = 0) la cámara se queda quieta, salvo que se permita.
        if (GardenTutorial.LockCamera) return;
        if (!moveWhilePaused && Time.timeScale <= 0f) return;

        // unscaledDeltaTime: la cámara responde aunque pausen el juego con Time.timeScale = 0.
        float dt = Time.unscaledDeltaTime;

        HandlePan(dt);
        HandleZoom();
        ApplyMovement(dt);
    }

    /// <summary>Lee WASD/flechas y mueve el objetivo sobre el plano XZ.</summary>
    private void HandlePan(float dt)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return; // no hay teclado conectado

        // Cada eje vale +1, -1 o 0 según las teclas pulsadas (WASD y flechas).
        float h = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float v = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);

        Vector3 input = new Vector3(h, 0f, v);
        if (input.sqrMagnitude < 0.0001f) return;

        // Normalizamos para que ir en diagonal no sea más rápido.
        input = Vector3.ClampMagnitude(input, 1f);

        float speed = moveSpeed;
        if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) speed *= fastMultiplier;

        if (scalePanWithZoom)
            speed *= Mathf.Lerp(0.5f, 1.5f, Mathf.InverseLerp(minZoom, maxZoom, _targetZoom));

        // Rotamos la dirección según el yaw de la cámara.
        Vector3 move = _yawRotation * input;
        _targetPosition += move * (speed * dt);
        ClampToBounds();
    }

    /// <summary>Lee la rueda del mouse y ajusta el zoom objetivo.</summary>
    private void HandleZoom()
    {
        if (!enableZoom) return;

        if (Mouse.current == null) return;

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f) return;

        // Según la plataforma, el valor llega como ±1 o como ±120 por "click" de rueda.
        // Lo normalizamos para que el zoom se sienta igual en todas.
        if (Mathf.Abs(scroll) > 10f) scroll /= 120f;

        // Rueda hacia adelante = acercar (valor menor).
        _targetZoom = Mathf.Clamp(_targetZoom - scroll * zoomSpeed, minZoom, maxZoom);
    }

    /// <summary>Acerca suavemente la cámara real a la posición y zoom objetivo.</summary>
    private void ApplyMovement(float dt)
    {
        if (_cam.orthographic)
        {
            Vector3 desired = new Vector3(_targetPosition.x, transform.position.y, _targetPosition.z);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity,
                smoothTime, Mathf.Infinity, dt);
            _cam.orthographicSize = Mathf.SmoothDamp(_cam.orthographicSize, _targetZoom,
                ref _zoomVelocity, smoothTime, Mathf.Infinity, dt);
        }
        else
        {
            // En perspectiva el zoom es la altura de la cámara.
            Vector3 desired = new Vector3(_targetPosition.x, _targetZoom, _targetPosition.z);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity,
                smoothTime, Mathf.Infinity, dt);
        }
    }

    private void ClampToBounds()
    {
        if (!useBounds) return;
        _targetPosition.x = Mathf.Clamp(_targetPosition.x, boundsMin.x, boundsMax.x);
        _targetPosition.z = Mathf.Clamp(_targetPosition.z, boundsMin.y, boundsMax.y);
    }

    /// <summary>Centra suavemente la cámara sobre un punto del mundo (ej. una planta).</summary>
    public void FocusOn(Vector3 worldPoint)
    {
        _targetPosition.x = worldPoint.x;
        _targetPosition.z = worldPoint.z;
        ClampToBounds();
    }

#if UNITY_EDITOR
    // Dibuja los límites en la vista Scene para ajustarlos fácilmente.
    private void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3((boundsMin.x + boundsMax.x) * 0.5f, 0f, (boundsMin.y + boundsMax.y) * 0.5f);
        Vector3 size = new Vector3(boundsMax.x - boundsMin.x, 0.1f, boundsMax.y - boundsMin.y);
        Gizmos.DrawWireCube(center, size);
    }
#endif
}
