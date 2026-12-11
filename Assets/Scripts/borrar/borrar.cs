using UnityEngine;
using UnityEngine.SceneManagement;

public class borrar : MonoBehaviour
{

    [Header("Menus")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject configPanel;

    [Header("Scene")]
    [SerializeField] private string gameSceneName = "GameScene";

    // Cargar la escena del juego
    public void EntrarJuego()
    {
        SceneManager.LoadScene(gameSceneName);
    }

    // Abrir configuracion
    public void AbrirConfiguracion()
    {
        mainMenuPanel.SetActive(false);
        configPanel.SetActive(true);
    }

    // Volver al menu principal
    public void VolverMenuPrincipal()
    {
        configPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
    }

    // Salir del juego
    public void SalirJuego()
    {
        Debug.Log("Cerrando juego...");

        Application.Quit();
    }
}


