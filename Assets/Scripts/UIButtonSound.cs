using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Reproduce un sonido cuando el rayo XR (o el mouse) pasa por encima de un botón
/// y otro sonido cuando se hace clic. Se agrega a cada botón de la UI.
/// Usa un AudioSource compartido (por ejemplo, el del UIManager) con PlayOneShot,
/// así varios botones pueden reutilizar la misma fuente.
/// </summary>
[RequireComponent(typeof(Button))]
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    // ---------- Constantes ----------

    private const float DefaultHoverVolume = 0.6f;
    private const float DefaultClickVolume = 1f;

    // ---------- Configuración (Inspector) ----------

    [Tooltip("AudioSource 2D compartido que reproduce los sonidos de la UI.")]
    [SerializeField] private AudioSource uiAudioSource;

    [Tooltip("Sonido al pasar el rayo por encima del botón (opcional).")]
    [SerializeField] private AudioClip hoverClip;

    [Tooltip("Sonido al presionar el botón (opcional).")]
    [SerializeField] private AudioClip clickClip;

    [Range(0f, 1f)]
    [SerializeField] private float hoverVolume = DefaultHoverVolume;

    [Range(0f, 1f)]
    [SerializeField] private float clickVolume = DefaultClickVolume;

    // ---------- Estado interno ----------

    private Button button;

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    // ---------- Eventos de puntero ----------

    /// <summary>Se llama cuando el rayo o el puntero entra en el botón.</summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.interactable)
        {
            PlayClip(hoverClip, hoverVolume);
        }
    }

    /// <summary>Se llama cuando se hace clic sobre el botón.</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (button.interactable)
        {
            PlayClip(clickClip, clickVolume);
        }
    }

    // ---------- Métodos privados ----------

    // Reproduce el clip solo si hay AudioSource y clip asignados.
    private void PlayClip(AudioClip clip, float volume)
    {
        if (uiAudioSource != null && clip != null)
        {
            uiAudioSource.PlayOneShot(clip, volume);
        }
    }
}
