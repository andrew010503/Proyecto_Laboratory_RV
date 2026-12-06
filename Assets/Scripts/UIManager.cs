using TMPro;
using UnityEngine;

/// <summary>
/// Controla los cuatro Canvas World Space del juego (Menú inicial, HUD, Game Over y You Win)
/// y el panel de Créditos. Escucha los eventos del GameManager para actualizar los textos
/// y expone los métodos públicos que se conectan a los botones (OnClick).
/// </summary>
public class UIManager : MonoBehaviour
{
    // ---------- Constantes ----------

    private const int SecondsPerMinute = 60;
    private const float DefaultLowTimeWarningSeconds = 10f;
    private const float DefaultButtonActionDelaySeconds = 0.25f;
    private const string DefaultCounterFormat = "{0}/{1}";
    private const string DefaultTimerFormat = "{0:00}:{1:00}";
    private const string DefaultPointingFormat = "Apuntando a: {0}";
    private static readonly Color DefaultLowTimeColor = new Color(1f, 0.3f, 0.3f, 1f);

    // ---------- Referencias (Inspector) ----------

    [Header("Referencias")]
    [Tooltip("GameManager de la escena.")]
    [SerializeField] private GameManager gameManager;

    [Header("Canvas (World Space)")]
    [SerializeField] private GameObject mainMenuCanvas;
    [SerializeField] private GameObject hudCanvas;
    [SerializeField] private GameObject gameOverCanvas;
    [SerializeField] private GameObject youWinCanvas;

    [Tooltip("Canvas que se muestra mientras la partida está en pausa.")]
    [SerializeField] private GameObject pauseCanvas;

    [Tooltip("Panel de créditos dentro del Canvas del menú inicial.")]
    [SerializeField] private GameObject creditsPanel;

    [Tooltip("Objetos del menú inicial que se ocultan mientras los créditos están abiertos (fondo y botones).")]
    [SerializeField] private GameObject[] hiddenWhileCreditsOpen;

    [Header("Textos del HUD")]
    [SerializeField] private TMP_Text sampleCounterText;
    [SerializeField] private TMP_Text timerText;

    [Tooltip("Texto que indica a qué muestra apunta el rayo.")]
    [SerializeField] private TMP_Text pointedSampleText;

    [Header("Formato de los textos del HUD")]
    [Tooltip("Formato del contador. {0} = recolectadas, {1} = requeridas. Ej: \"{0}/{1}\" o \"Muestras: {0}/{1}\".")]
    [SerializeField] private string counterFormat = DefaultCounterFormat;

    [Tooltip("Formato del temporizador. {0} = minutos, {1} = segundos. Ej: \"{0:00}:{1:00}\".")]
    [SerializeField] private string timerFormat = DefaultTimerFormat;

    [Tooltip("Formato del texto de la muestra apuntada. {0} = nombre de la muestra.")]
    [SerializeField] private string pointingFormat = DefaultPointingFormat;

    [Header("Aviso de poco tiempo")]
    [Tooltip("Segundos restantes a partir de los cuales el temporizador cambia de color. " +
             "El color normal es el que tenga el texto del temporizador en su TextMeshPro.")]
    [SerializeField] private float lowTimeWarningSeconds = DefaultLowTimeWarningSeconds;
    [SerializeField] private Color lowTimeTimerColor = DefaultLowTimeColor;

    [Header("Transiciones")]
    [Tooltip("Espera (en segundos) antes de recargar la escena o salir, para que se escuche el clic del botón.")]
    [SerializeField] private float buttonActionDelaySeconds = DefaultButtonActionDelaySeconds;

    // Evita ejecutar dos veces una acción de escena si se presiona varias veces el botón.
    private bool isSceneActionPending;

    // Color original del texto del temporizador (el que se configuró en su TextMeshPro).
    private Color normalTimerColor = Color.white;

    // Último segundo mostrado en el temporizador: evita reconstruir el texto (y generar basura) en cada frame.
    private const int NoDisplayedSecond = -1;
    private int lastDisplayedTotalSeconds = NoDisplayedSecond;

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        // Guardamos el color configurado en el Inspector para restaurarlo cuando no haya aviso de poco tiempo.
        if (timerText != null)
        {
            normalTimerColor = timerText.color;
        }
    }

    private void OnEnable()
    {
        if (gameManager == null)
        {
            Debug.LogError($"{name}: falta asignar el GameManager en el Inspector.", this);
            return;
        }

        // Nos suscribimos a los eventos del GameManager.
        gameManager.StateChanged += OnGameStateChanged;
        gameManager.RemainingTimeChanged += OnRemainingTimeChanged;
        gameManager.CollectedCountChanged += OnCollectedCountChanged;
        gameManager.PointedSampleChanged += OnPointedSampleChanged;
    }

    private void OnDisable()
    {
        if (gameManager == null)
        {
            return;
        }

        gameManager.StateChanged -= OnGameStateChanged;
        gameManager.RemainingTimeChanged -= OnRemainingTimeChanged;
        gameManager.CollectedCountChanged -= OnCollectedCountChanged;
        gameManager.PointedSampleChanged -= OnPointedSampleChanged;
    }

    private void Start()
    {
        if (gameManager == null)
        {
            return;
        }

        // Dibujamos la UI con el estado actual por si el GameManager ya inició antes que este script.
        OnGameStateChanged(gameManager.CurrentState);
        OnCollectedCountChanged(gameManager.CollectedSampleCount, gameManager.RequiredSampleCount);
        OnRemainingTimeChanged(gameManager.RemainingTimeSeconds);
        OnPointedSampleChanged(null);
    }

    // ---------- Métodos para los botones (OnClick) ----------

    /// <summary>Botón "Iniciar juego" del menú inicial.</summary>
    public void OnStartGameButton()
    {
        gameManager.StartGame();
    }

    /// <summary>Botón "Créditos": muestra el panel de créditos.</summary>
    public void OnShowCreditsButton()
    {
        SetCreditsVisible(true);
    }

    /// <summary>Botón "Cerrar" del panel de créditos: lo oculta.</summary>
    public void OnHideCreditsButton()
    {
        SetCreditsVisible(false);
    }

    /// <summary>Botón "Pausa" (opcional, por ejemplo en un HUD interactivo): pausa la partida.</summary>
    public void OnPauseButton()
    {
        gameManager.PauseGame();
    }

    /// <summary>Botón "Continuar" del menú de pausa: reanuda la partida.</summary>
    public void OnResumeButton()
    {
        gameManager.ResumeGame();
    }

    /// <summary>Botón "Reiniciar" (Game Over y You Win): recarga la escena y empieza a jugar.</summary>
    public void OnRestartButton()
    {
        RunAfterDelay(gameManager.RestartGame);
    }

    /// <summary>Botón "Volver al menú" (Game Over y You Win): recarga la escena y muestra el menú inicial.</summary>
    public void OnBackToMenuButton()
    {
        RunAfterDelay(gameManager.ReturnToMainMenu);
    }

    /// <summary>Botón "Salir": cierra la aplicación.</summary>
    public void OnQuitButton()
    {
        RunAfterDelay(gameManager.QuitApplication);
    }

    // ---------- Respuesta a los eventos del GameManager ----------

    // Muestra solo el Canvas que corresponde al estado actual.
    private void OnGameStateChanged(GameState newState)
    {
        SetActiveSafe(mainMenuCanvas, newState == GameState.MainMenu);
        SetActiveSafe(hudCanvas, newState == GameState.Playing);
        SetActiveSafe(gameOverCanvas, newState == GameState.Lost);
        SetActiveSafe(youWinCanvas, newState == GameState.Won);
        SetActiveSafe(pauseCanvas, newState == GameState.Paused);

        // Los créditos siempre empiezan ocultos.
        SetCreditsVisible(false);
    }

    // Actualiza el texto del temporizador en formato mm:ss.
    private void OnRemainingTimeChanged(float remainingSeconds)
    {
        if (timerText == null)
        {
            return;
        }

        // Redondeamos hacia arriba para que "00:00" aparezca solo al terminar el tiempo.
        int totalSeconds = Mathf.CeilToInt(remainingSeconds);

        // El texto solo cambia una vez por segundo; el resto de los frames no hay nada que actualizar.
        if (totalSeconds == lastDisplayedTotalSeconds)
        {
            return;
        }

        lastDisplayedTotalSeconds = totalSeconds;
        int minutes = totalSeconds / SecondsPerMinute;
        int seconds = totalSeconds % SecondsPerMinute;

        timerText.text = string.Format(timerFormat, minutes, seconds);
        timerText.color = remainingSeconds <= lowTimeWarningSeconds ? lowTimeTimerColor : normalTimerColor;
    }

    // Actualiza el contador "Muestras: X/N".
    private void OnCollectedCountChanged(int collectedCount, int requiredCount)
    {
        if (sampleCounterText != null)
        {
            sampleCounterText.text = string.Format(counterFormat, collectedCount, requiredCount);
        }
    }

    // Muestra el nombre de la muestra apuntada por el rayo, o limpia el texto.
    private void OnPointedSampleChanged(string sampleDisplayName)
    {
        if (pointedSampleText != null)
        {
            pointedSampleText.text = string.IsNullOrEmpty(sampleDisplayName)
                ? string.Empty
                : string.Format(pointingFormat, sampleDisplayName);
        }
    }

    // ---------- Métodos privados ----------

    // Muestra u oculta los créditos y, a la inversa, el contenido del menú que queda detrás.
    private void SetCreditsVisible(bool isVisible)
    {
        SetActiveSafe(creditsPanel, isVisible);

        if (hiddenWhileCreditsOpen == null)
        {
            return;
        }

        foreach (GameObject menuElement in hiddenWhileCreditsOpen)
        {
            SetActiveSafe(menuElement, !isVisible);
        }
    }

    // Activa o desactiva un objeto solo si está asignado (evita errores si falta alguno).
    private static void SetActiveSafe(GameObject target, bool isActive)
    {
        if (target != null)
        {
            target.SetActive(isActive);
        }
    }

    // Ejecuta una acción de escena tras una breve espera (en tiempo real) para no cortar el sonido del clic.
    private void RunAfterDelay(System.Action sceneAction)
    {
        if (isSceneActionPending)
        {
            return;
        }

        isSceneActionPending = true;
        StartCoroutine(RunAfterDelayRoutine(sceneAction));
    }

    private System.Collections.IEnumerator RunAfterDelayRoutine(System.Action sceneAction)
    {
        yield return new WaitForSecondsRealtime(buttonActionDelaySeconds);
        isSceneActionPending = false;
        sceneAction?.Invoke();
    }
}
