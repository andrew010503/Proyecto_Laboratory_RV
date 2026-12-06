using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Estados posibles de la partida.
/// </summary>
public enum GameState
{
    MainMenu,   // El jugador está en el menú inicial.
    Playing,    // La partida está en curso y el temporizador corre.
    Paused,     // La partida está pausada: el tiempo y la física se detienen.
    Won,        // El jugador recolectó todas las muestras a tiempo.
    Lost        // Se acabó el tiempo antes de recolectar todas las muestras.
}

/// <summary>
/// "Cerebro" del mini-juego: guarda la configuración, controla el temporizador,
/// cuenta las muestras recolectadas y decide cuándo se gana o se pierde.
/// Los demás scripts (UI, bandeja, muestras) se comunican a través de él.
/// </summary>
public class GameManager : MonoBehaviour
{
    // ---------- Constantes ----------

    // Valores por defecto que aparecen en el Inspector al agregar el componente.
    private const int DefaultRequiredSampleCount = 3;
    private const float DefaultTimeLimitSeconds = 75f;

    // Límites mínimos para evitar configuraciones inválidas desde el Inspector.
    private const int MinimumRequiredSampleCount = 1;
    private const float MinimumTimeLimitSeconds = 5f;

    // ---------- Configuración (Inspector) ----------

    [Header("Configuración de la partida")]
    [Tooltip("Cantidad de muestras que el jugador debe depositar en la bandeja para ganar.")]
    [SerializeField] private int requiredSampleCount = DefaultRequiredSampleCount;

    [Tooltip("Tiempo disponible en segundos para recolectar todas las muestras.")]
    [SerializeField] private float timeLimitSeconds = DefaultTimeLimitSeconds;

    [Header("Feedback de fin de partida (opcional)")]
    [Tooltip("AudioSource que suena al ganar.")]
    [SerializeField] private AudioSource winAudioSource;

    [Tooltip("AudioSource que suena al perder.")]
    [SerializeField] private AudioSource loseAudioSource;

    [Tooltip("Partículas que se reproducen al ganar (por ejemplo, confeti).")]
    [SerializeField] private ParticleSystem winParticles;

    // ---------- Estado interno ----------

    // Si es true, al recargar la escena la partida empieza directamente (sin menú).
    // Es "static" para que sobreviva a la recarga de la escena.
    private static bool startPlayingOnSceneLoad;

    private float remainingTimeSeconds;
    private int collectedSampleCount;

    // ---------- Eventos que escucha la UI ----------

    /// <summary>Se dispara cuando cambia el estado de la partida.</summary>
    public event Action<GameState> StateChanged;

    /// <summary>Se dispara cada frame mientras corre el tiempo (segundos restantes).</summary>
    public event Action<float> RemainingTimeChanged;

    /// <summary>Se dispara cuando cambia el contador (recolectadas, requeridas).</summary>
    public event Action<int, int> CollectedCountChanged;

    /// <summary>Se dispara cuando el rayo empieza a apuntar a una muestra (nombre) o deja de hacerlo (null).</summary>
    public event Action<string> PointedSampleChanged;

    // ---------- Propiedades públicas de solo lectura ----------

    /// <summary>Estado actual de la partida.</summary>
    public GameState CurrentState { get; private set; } = GameState.MainMenu;

    /// <summary>Cantidad de muestras necesarias para ganar.</summary>
    public int RequiredSampleCount => requiredSampleCount;

    /// <summary>Cantidad de muestras depositadas actualmente en la bandeja.</summary>
    public int CollectedSampleCount => collectedSampleCount;

    /// <summary>Segundos que quedan de partida.</summary>
    public float RemainingTimeSeconds => remainingTimeSeconds;

    // ---------- Ciclo de vida de Unity ----------

    // Se ejecuta en el Inspector cada vez que se cambia un valor: asegura valores válidos.
    private void OnValidate()
    {
        requiredSampleCount = Mathf.Max(MinimumRequiredSampleCount, requiredSampleCount);
        timeLimitSeconds = Mathf.Max(MinimumTimeLimitSeconds, timeLimitSeconds);
    }

    private void Start()
    {
        // Valores iniciales del contador y del tiempo.
        remainingTimeSeconds = timeLimitSeconds;
        collectedSampleCount = 0;

        // Si venimos de "Reiniciar", empezamos a jugar de inmediato; si no, mostramos el menú.
        if (startPlayingOnSceneLoad)
        {
            startPlayingOnSceneLoad = false;
            StartGame();
        }
        else
        {
            ChangeState(GameState.MainMenu);
        }

        // Notificamos los valores iniciales para que la UI se dibuje correctamente.
        CollectedCountChanged?.Invoke(collectedSampleCount, requiredSampleCount);
        RemainingTimeChanged?.Invoke(remainingTimeSeconds);
    }

    private void Update()
    {
        // El temporizador solo corre durante la partida.
        if (CurrentState != GameState.Playing)
        {
            return;
        }

        // Restamos el tiempo transcurrido desde el último frame, sin bajar de cero.
        remainingTimeSeconds = Mathf.Max(0f, remainingTimeSeconds - Time.deltaTime);
        RemainingTimeChanged?.Invoke(remainingTimeSeconds);

        // Si el tiempo llegó a cero, el jugador pierde (Game Over).
        if (remainingTimeSeconds <= 0f)
        {
            ChangeState(GameState.Lost);
        }
    }

    // ---------- Control de la partida ----------

    /// <summary>
    /// Inicia la partida: reinicia el tiempo y el contador y pasa al estado Playing.
    /// </summary>
    public void StartGame()
    {
        remainingTimeSeconds = timeLimitSeconds;
        collectedSampleCount = 0;

        CollectedCountChanged?.Invoke(collectedSampleCount, requiredSampleCount);
        RemainingTimeChanged?.Invoke(remainingTimeSeconds);

        ChangeState(GameState.Playing);
    }

    /// <summary>
    /// Suma una muestra al contador. La llama la bandeja cuando una muestra encaja en una ranura.
    /// </summary>
    public void AddCollectedSample()
    {
        // Contamos durante la partida y también en pausa, para que el contador siga sincronizado con la bandeja.
        if (!IsGameInProgress)
        {
            return;
        }

        collectedSampleCount = Mathf.Min(collectedSampleCount + 1, requiredSampleCount);
        CollectedCountChanged?.Invoke(collectedSampleCount, requiredSampleCount);

        // En pausa no se gana; la condición se revisa al reanudar.
        CheckWinCondition();
    }

    /// <summary>
    /// Resta una muestra al contador. La llama la bandeja cuando se saca una muestra de una ranura.
    /// </summary>
    public void RemoveCollectedSample()
    {
        if (!IsGameInProgress)
        {
            return;
        }

        collectedSampleCount = Mathf.Max(collectedSampleCount - 1, 0);
        CollectedCountChanged?.Invoke(collectedSampleCount, requiredSampleCount);
    }

    /// <summary>
    /// Informa qué muestra está apuntando el rayo (o null si ya no apunta a ninguna).
    /// La llaman las muestras para que la UI lo muestre en el HUD.
    /// </summary>
    public void ReportPointedSample(string sampleDisplayName)
    {
        PointedSampleChanged?.Invoke(sampleDisplayName);
    }

    // ---------- Pausa ----------

    /// <summary>
    /// Pausa la partida: el temporizador se detiene (solo corre en estado Playing).
    /// No se usa Time.timeScale para no congelar el tracking ni el simulador XR;
    /// el bloqueo de interacciones y locomoción lo aplica PauseController.
    /// Solo tiene efecto mientras se está jugando.
    /// </summary>
    public void PauseGame()
    {
        if (CurrentState != GameState.Playing)
        {
            return;
        }

        ChangeState(GameState.Paused);
    }

    /// <summary>
    /// Reanuda la partida pausada y revisa si se completó la recolección durante la pausa.
    /// </summary>
    public void ResumeGame()
    {
        if (CurrentState != GameState.Paused)
        {
            return;
        }

        ChangeState(GameState.Playing);
        CheckWinCondition();
    }

    /// <summary>
    /// Alterna entre pausa y partida. Lo usa el botón de pausa del control o del teclado.
    /// </summary>
    public void TogglePause()
    {
        if (CurrentState == GameState.Playing)
        {
            PauseGame();
        }
        else if (CurrentState == GameState.Paused)
        {
            ResumeGame();
        }
    }

    // ---------- Escena y aplicación ----------

    /// <summary>
    /// Recarga la escena y comienza una nueva partida directamente (sin pasar por el menú).
    /// </summary>
    public void RestartGame()
    {
        startPlayingOnSceneLoad = true;
        ReloadActiveScene();
    }

    /// <summary>
    /// Recarga la escena y muestra el menú inicial.
    /// </summary>
    public void ReturnToMainMenu()
    {
        startPlayingOnSceneLoad = false;
        ReloadActiveScene();
    }

    /// <summary>
    /// Cierra la aplicación. En el Editor detiene el Play Mode.
    /// </summary>
    public void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Métodos privados ----------

    // Vuelve a cargar la escena actual. En el build requiere que esté en Build Profiles > Scene List;
    // en el Editor, si no está en la lista, la recarga igualmente por su ruta.
    private void ReloadActiveScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();

        // buildIndex es -1 cuando la escena no está agregada a la lista de escenas del build.
        if (activeScene.buildIndex >= 0)
        {
            SceneManager.LoadScene(activeScene.buildIndex);
            return;
        }

#if UNITY_EDITOR
        Debug.LogWarning($"La escena '{activeScene.name}' no está en File > Build Profiles > Scene List. " +
                         "Se recarga por ruta solo en el Editor; agrégala a la lista para que funcione en el build.");
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            activeScene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        Debug.LogError($"La escena '{activeScene.name}' no está en la lista de escenas del build; no se puede reiniciar.");
#endif
    }

    // True mientras hay una partida en curso (jugando o en pausa).
    private bool IsGameInProgress => CurrentState == GameState.Playing || CurrentState == GameState.Paused;

    // Pasa a "Won" si se juntaron todas las muestras y la partida no está en pausa.
    private void CheckWinCondition()
    {
        if (CurrentState == GameState.Playing && collectedSampleCount >= requiredSampleCount)
        {
            ChangeState(GameState.Won);
        }
    }

    // Cambia el estado, reproduce el feedback de fin de partida y avisa a quien escuche.
    private void ChangeState(GameState newState)
    {
        CurrentState = newState;

        if (newState == GameState.Won)
        {
            if (winAudioSource != null) winAudioSource.Play();
            if (winParticles != null) winParticles.Play();
        }
        else if (newState == GameState.Lost)
        {
            if (loseAudioSource != null) loseAudioSource.Play();
        }

        StateChanged?.Invoke(newState);
    }
}
