using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bandeja donde el jugador deposita las muestras.
/// Cada ranura es un XRSocketInteractor (snap zone): cuando una muestra encaja,
/// se reproducen partículas y sonido y se suma al contador del GameManager.
/// Si se saca una muestra de una ranura, el contador baja.
/// </summary>
public class SampleTray : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("GameManager de la escena.")]
    [SerializeField] private GameManager gameManager;

    [Tooltip("Ranuras de la bandeja (una por muestra).")]
    [SerializeField] private List<XRSocketInteractor> slotSockets = new List<XRSocketInteractor>();

    [Header("Feedback visual")]
    [Tooltip("Partículas que se reproducen al depositar una muestra.")]
    [SerializeField] private ParticleSystem depositParticles;

    [Header("Feedback sonoro")]
    [Tooltip("AudioSource de la bandeja.")]
    [SerializeField] private AudioSource trayAudioSource;

    [Tooltip("Sonido al depositar una muestra.")]
    [SerializeField] private AudioClip depositClip;

    [Tooltip("Sonido al sacar una muestra de la bandeja.")]
    [SerializeField] private AudioClip removeClip;

    // Muestras que están actualmente dentro de alguna ranura (evita contar dos veces la misma).
    private readonly HashSet<CollectibleSample> depositedSamples = new HashSet<CollectibleSample>();

    // ---------- Ciclo de vida de Unity ----------

    private void OnEnable()
    {
        // Escuchamos los eventos de selección de cada ranura.
        foreach (XRSocketInteractor socket in slotSockets)
        {
            if (socket == null) continue;
            socket.selectEntered.AddListener(OnSampleInserted);
            socket.selectExited.AddListener(OnSampleRemoved);
        }
    }

    private void OnDisable()
    {
        foreach (XRSocketInteractor socket in slotSockets)
        {
            if (socket == null) continue;
            socket.selectEntered.RemoveListener(OnSampleInserted);
            socket.selectExited.RemoveListener(OnSampleRemoved);
        }
    }

    private void Start()
    {
        if (gameManager == null)
        {
            Debug.LogError($"{name}: falta asignar el GameManager en el Inspector.", this);
            return;
        }

        // Aviso útil si la bandeja tiene menos ranuras que las muestras requeridas.
        if (slotSockets.Count < gameManager.RequiredSampleCount)
        {
            Debug.LogWarning($"{name}: tiene {slotSockets.Count} ranuras pero se requieren {gameManager.RequiredSampleCount} muestras.", this);
        }
    }

    // ---------- Eventos de las ranuras ----------

    // Se llama cuando un objeto encaja en una ranura.
    private void OnSampleInserted(SelectEnterEventArgs args)
    {
        // Solo nos interesan las muestras recolectables.
        CollectibleSample sample = args.interactableObject.transform.GetComponent<CollectibleSample>();
        if (sample == null || !depositedSamples.Add(sample))
        {
            return;
        }

        // Quitamos el brillo por si el rayo la estaba apuntando al soltarla.
        sample.SetHighlighted(false);

        // Feedback visual y sonoro.
        if (depositParticles != null)
        {
            depositParticles.transform.position = args.interactorObject.transform.position;
            depositParticles.Play();
        }
        PlayClip(depositClip);

        // Sumamos la muestra al contador (X/N).
        gameManager.AddCollectedSample();
    }

    // Se llama cuando un objeto sale de una ranura (el jugador lo vuelve a tomar).
    private void OnSampleRemoved(SelectExitEventArgs args)
    {
        // Si la escena se está cerrando o recargando, ignoramos el evento.
        if (args.isCanceled)
        {
            return;
        }

        CollectibleSample sample = args.interactableObject.transform.GetComponent<CollectibleSample>();
        if (sample == null || !depositedSamples.Remove(sample))
        {
            return;
        }

        PlayClip(removeClip);

        // Restamos la muestra del contador.
        gameManager.RemoveCollectedSample();
    }

    // ---------- Métodos privados ----------

    // Reproduce un sonido una sola vez si hay AudioSource y clip asignados.
    private void PlayClip(AudioClip clip)
    {
        if (trayAudioSource != null && clip != null)
        {
            trayAudioSource.PlayOneShot(clip);
        }
    }
}
