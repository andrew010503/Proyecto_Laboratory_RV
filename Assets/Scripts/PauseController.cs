using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Permite pausar y reanudar la partida con el botón Menú de los controles XR
/// (o Esc / P en el teclado). Mientras la partida está en pausa, bloquea la selección
/// de los interactores del jugador (no se puede agarrar ni teletransportarse)
/// y desactiva la locomoción. El rayo sigue funcionando sobre la UI.
/// </summary>
public class PauseController : MonoBehaviour
{
    // ---------- Constantes ----------

    private const string PauseActionName = "Pause";

    // Rutas de entrada (Input System) que alternan la pausa.
    private static readonly string[] PauseBindingPaths =
    {
        "<XRController>{LeftHand}/menuButton",
        "<XRController>{RightHand}/menuButton",
        "<Keyboard>/escape",
        "<Keyboard>/p"
    };

    // ---------- Referencias (Inspector) ----------

    [Header("Referencias")]
    [Tooltip("GameManager de la escena.")]
    [SerializeField] private GameManager gameManager;

    [Header("Bloqueo durante la pausa")]
    [Tooltip("Interactores del jugador cuya selección se bloquea en pausa (Near-Far, Teleport, Poke...).")]
    [SerializeField] private List<XRBaseInteractor> interactorsBlockedWhilePaused = new List<XRBaseInteractor>();

    [Tooltip("Objetos que se desactivan en pausa (por ejemplo, Locomotion del XR Origin).")]
    [SerializeField] private List<GameObject> objectsDisabledWhilePaused = new List<GameObject>();

    // ---------- Estado interno ----------

    private InputAction pauseAction;

    // Valores originales de allowSelect, para restaurarlos al reanudar.
    private readonly Dictionary<XRBaseInteractor, bool> originalAllowSelect = new Dictionary<XRBaseInteractor, bool>();
    private bool isPauseApplied;

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        // Creamos la acción en código para no modificar el archivo de Input Actions del proyecto.
        pauseAction = new InputAction(PauseActionName, InputActionType.Button);
        foreach (string bindingPath in PauseBindingPaths)
        {
            pauseAction.AddBinding(bindingPath);
        }
    }

    private void OnEnable()
    {
        pauseAction.performed += OnPausePerformed;
        pauseAction.Enable();

        if (gameManager != null)
        {
            gameManager.StateChanged += OnGameStateChanged;
        }
        else
        {
            Debug.LogError($"{name}: falta asignar el GameManager en el Inspector.", this);
        }
    }

    private void OnDisable()
    {
        pauseAction.performed -= OnPausePerformed;
        pauseAction.Disable();

        if (gameManager != null)
        {
            gameManager.StateChanged -= OnGameStateChanged;
        }

        // Nunca dejamos al jugador bloqueado si este componente se desactiva.
        ApplyPauseRestrictions(false);
    }

    private void OnDestroy()
    {
        pauseAction?.Dispose();
    }

    // ---------- Métodos públicos ----------

    /// <summary>Alterna la pausa de la partida (también se puede llamar desde un botón de UI).</summary>
    public void TogglePause()
    {
        if (gameManager != null)
        {
            gameManager.TogglePause();
        }
    }

    // ---------- Eventos ----------

    // Se llama al presionar el botón Menú / Esc / P.
    private void OnPausePerformed(InputAction.CallbackContext context)
    {
        TogglePause();
    }

    // Aplica o quita los bloqueos según el estado de la partida.
    private void OnGameStateChanged(GameState newState)
    {
        ApplyPauseRestrictions(newState == GameState.Paused);
    }

    // ---------- Métodos privados ----------

    // Bloquea (o restaura) la selección de los interactores y los objetos de locomoción.
    private void ApplyPauseRestrictions(bool isPaused)
    {
        if (isPaused == isPauseApplied)
        {
            return;
        }

        isPauseApplied = isPaused;

        foreach (XRBaseInteractor interactor in interactorsBlockedWhilePaused)
        {
            if (interactor == null) continue;

            if (isPaused)
            {
                originalAllowSelect[interactor] = interactor.allowSelect;
                interactor.allowSelect = false;
            }
            else if (originalAllowSelect.TryGetValue(interactor, out bool originalValue))
            {
                interactor.allowSelect = originalValue;
            }
        }

        foreach (GameObject target in objectsDisabledWhilePaused)
        {
            // Ignoramos objetos destruidos o cuya escena se está descargando (por ejemplo, al reiniciar).
            if (target != null && target.scene.isLoaded)
            {
                target.SetActive(!isPaused);
            }
        }
    }
}
