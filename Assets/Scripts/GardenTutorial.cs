using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GardenTutorial : MonoBehaviour
{
    public enum Goal { Dialogo, ElegirLechuga, Sembrar, ElegirRegadera, Regar, Fertilizar, Inspeccionar, Tienda, Boton, CerrarFicha }
    [Serializable]
    public class Step
    {
        public string titulo;
        [TextArea(2, 6)] public string texto;
        public Goal objetivo;
        [Tooltip("Botón a destacar. Para Boton, avanza cuando se pulsa.")]
        public Button boton;
        [TextArea(1, 4)] public string alSeleccionar;
        public Sprite expresion;
        public bool flecha = true;
        public bool oscurecer = true;
        public bool bloquearCamara = true;
        public bool pausarCultivos = true;
    }

    [Header("Guía")]
    [SerializeField] private bool iniciarPrimeraVez = true;
    [SerializeField] private string nombre = "Lina";
    [SerializeField] private List<Step> pasos = new List<Step>();
    [Header("Sprites opcionales")]
    [SerializeField] private Sprite personaje, globo, flecha, continuar;
    [Header("Escena")]
    [SerializeField] private PlantPlacementController siembra;
    [SerializeField] private ToolController herramientas;
    [SerializeField] private GardenZone huerto;
    [SerializeField] private AutoHidePanel barra;
    [SerializeField] private Camera camara;

    private const string Key = "Plantz.Tutorial.v1";
    private Collider plot;
    private static GardenTutorial active;
    private TutorialView view;
    private int index;
    private Plant plant;
    private PlantDetailPanel detail;
    private bool applying, navigation;
    private Step Current => pasos[index];
    private Goal Objective => Current.objetivo;
    public static bool Running => active != null;
    public static bool FreezePlants => Running && active.Current.pausarCultivos;
    public static bool LockCamera => Running && active.Current.bloquearCamara;
    public static bool AllowsPlant(Plant target) => !Running || active.plant == target;
    public static bool AllowSelection => !Running || active.Objective == Goal.Inspeccionar;
    public static bool BlocksPointer => !active.WorldStep || active.view.OverPanel(GameInput.PointerPosition);
    private bool WorldStep => Objective == Goal.Sembrar || Objective == Goal.Regar ||
        Objective == Goal.Inspeccionar || applying;

    private void Start()
    {
        plot = huerto.GetComponent<Collider>();
        view = new TutorialView(transform, personaje, globo, flecha, continuar, Advance, Finish, Begin);
        if (iniciarPrimeraVez && PlayerPrefs.GetInt(Key) == 0) Begin();
    }

    [ContextMenu("Reiniciar primera visita")]
    public void ResetVisit() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }

    public void Begin()
    {
        if (Running || view == null || pasos.Count == 0) return;
        if (PauseMenu.IsPaused) PauseMenu.Instance.Hide();
        if (!ValidateSteps(out int cost)) return;
        if (!GameEconomy.CanAffordOrWarn(cost, "completar el tutorial")) return;
        if (ShopWindow.Instance != null) ShopWindow.Instance.Hide();
        if (EventSystem.current != null)
        {
            navigation = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            EventSystem.current.SetSelectedGameObject(null);
        }
        plant = null;
        index = 0;
        active = this;
        barra.SetPinned(true);
        siembra.OnPlanted += Planted;
        herramientas.OnToolChanged += Selected;
        herramientas.ToolApplied += Applied;
        view.Show(true);
        Present();
    }

    private bool ValidateSteps(out int cost)
    {
        cost = 0;
        bool planted = false, water = false;
        PlantSpawnButton seed = null;
        for (int i = 0; i < pasos.Count; i++)
        {
            Step step = pasos[i];
            bool valid = true;
            switch (step.objetivo)
            {
                case Goal.ElegirLechuga:
                    seed = step.boton != null ? step.boton.GetComponent<PlantSpawnButton>() : null;
                    valid = seed != null;
                    water = false;
                    break;
                case Goal.Sembrar:
                    valid = seed != null;
                    if (valid) cost += seed.SeedlingPrice;
                    planted = true;
                    seed = null;
                    break;
                case Goal.ElegirRegadera:
                    valid = step.boton != null && step.boton.GetComponent<ToolButton>()?.Type == ToolType.Water;
                    water = true;
                    seed = null;
                    break;
                case Goal.Regar:
                    valid = planted && water;
                    cost += GameEconomy.PriceOf(ToolType.Water);
                    water = false;
                    break;
                case Goal.Fertilizar:
                    valid = planted && step.boton != null && step.boton.GetComponent<ToolButton>()?.Type == ToolType.Fertilizer;
                    cost += GameEconomy.PriceOf(ToolType.Fertilizer);
                    water = false;
                    seed = null;
                    break;
                case Goal.Inspeccionar: valid = planted && !water && seed == null; break;
                case Goal.CerrarFicha: valid = planted; break;
                case Goal.Tienda: valid = step.boton != null && step.boton.GetComponent<ShopTrigger>() != null; break;
                case Goal.Boton: valid = step.boton != null; break;
            }
            if (valid) continue;
            Debug.LogWarning($"Tutorial, paso {i+1} ({step.objetivo}). Revisa el botón y el orden de las acciones.", this);
            return false;
        }
        return true;
    }

    private void Present()
    {
        // También permite abrir la tienda si se elimina el paso de cierre en el Inspector.
        if (Objective == Goal.Tienda && detail != null && detail.IsOpen) detail.Hide();
        if (Objective == Goal.CerrarFicha && detail != null && detail.CloseButton == null) detail.Hide();
        applying = Objective == Goal.Fertilizar && herramientas.CurrentTool == ToolType.Fertilizer;
        if (Objective == Goal.Boton && Current.boton != null) Current.boton.onClick.AddListener(Advance);
        Display();
    }

    private void Display()
    {
        view.Display(Current, nombre, index, pasos.Count, applying, WorldStep);
        Layout();
    }

    private void Selected(ToolType type)
    {
        if (Objective == Goal.ElegirRegadera && type == ToolType.Water) Advance();
        else if (Objective == Goal.Fertilizar && type == ToolType.Fertilizer)
        {
            applying = true;
            Display();
        }
    }

    private void Planted(Plant p)
    {
        if (Objective != Goal.Sembrar) return;
        plant = p;
        detail = p.GetComponentInChildren<PlantDetailPanel>(true);
        Advance();
    }

    private void Applied(ToolType tool, Plant target)
    {
        if (target != plant) return;
        if ((Objective == Goal.Regar && tool == ToolType.Water) ||
            (Objective == Goal.Fertilizar && tool == ToolType.Fertilizer)) Advance();
    }

    private void LateUpdate()
    {
        if (view == null) return;
        view.Replay(PauseMenu.IsPaused && !Running);
        if (active != this) return;
        if ((Objective == Goal.ElegirLechuga && siembra.IsHoldingPlant) ||
            (Objective == Goal.Inspeccionar && detail != null && detail.IsOpen) ||
            (Objective == Goal.CerrarFicha && (detail == null || !detail.IsOpen)) ||
            (Objective == Goal.Tienda && ShopWindow.Instance != null && ShopWindow.Instance.IsOpen))
        {
            Advance();
            return;
        }
        Layout();
    }

    private void Layout()
    {
        Vector3 focus = Objective == Goal.Sembrar ? plot.bounds.center : plant != null ? plant.transform.position : Vector3.zero;
        Button button = Objective == Goal.CerrarFicha && detail != null ? detail.CloseButton : Current.boton;
        view.Layout(Current, WorldStep, focus, camara, button);
    }

    private void Unbind()
    {
        if (Objective == Goal.Boton && Current.boton != null) Current.boton.onClick.RemoveListener(Advance);
    }

    private void Advance()
    {
        if (active != this) return;
        if (index + 1 >= pasos.Count) { Finish(); return; }
        Unbind();
        index++;
        Present();
    }

    private void Finish()
    {
        if (active != this) return;
        StopGuide();
        PlayerPrefs.SetInt(Key, 1);
        PlayerPrefs.Save();
    }

    private void OnDisable()
    {
        if (active == this) StopGuide();
        view?.Replay(false);
    }

    private void StopGuide()
    {
        Unbind();
        active = null;
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = navigation;
        if (barra != null) barra.SetPinned(false);
        if (siembra != null)
        {
            siembra.OnPlanted -= Planted;
            if (siembra.IsHoldingPlant) siembra.CancelPlacement();
        }
        if (herramientas != null)
        {
            herramientas.OnToolChanged -= Selected;
            herramientas.ToolApplied -= Applied;
            if (herramientas.CurrentTool != ToolType.None) herramientas.CancelTool();
        }
        if (detail != null && detail.IsOpen) detail.Hide();
        view.Show(false);
    }
}
