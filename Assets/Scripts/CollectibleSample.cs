using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Muestra recolectable del laboratorio (tubo de ensayo, frasco, etc.).
/// Interacción principal: al apuntarla con el rayo del control se resalta (brillo)
/// y suena un sonido. También se puede agarrar (grab).
/// Debe estar en el mismo GameObject que un XRGrabInteractable.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class CollectibleSample : MonoBehaviour
{
    // ---------- Constantes ----------

    // Nombres de las propiedades de color en los materiales Lit de URP.
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");

    // Valores por defecto del Inspector.
    private const string DefaultDisplayName = "Muestra";
    private const float DefaultRayHoverMinimumDistance = 0.3f;
    private static readonly Color DefaultHighlightColor = new Color(0.2f, 1f, 0.6f, 1f);
    private const float DefaultMinimumImpactSpeed = 0.4f;
    private const float DefaultMaximumImpactSpeed = 4f;
    private const float DefaultImpactCooldown = 0.15f;
    private const float DefaultMinimumImpactVolume = 0.2f;
    private static readonly Color DefaultHeldGlowColor = new Color(1f, 0.85f, 0.3f, 1f); // Modified
    private const float DefaultHeldTintStrength = 0.45f; // Modified
    private const float FullTintStrength = 1f; // Modified
    private const float NoTintStrength = 0f; // Modified

    // ---------- Configuración (Inspector) ----------

    [Header("Identificación")]
    [Tooltip("Nombre que se muestra en el HUD al apuntar a esta muestra.")]
    [SerializeField] private string displayName = DefaultDisplayName;

    [Header("Referencias")]
    [Tooltip("GameManager de la escena.")]
    [SerializeField] private GameManager gameManager;

    [Header("Resaltado (feedback visual)")]
    [Tooltip("Color del brillo cuando el rayo apunta a la muestra.")]
    [SerializeField] private Color highlightColor = DefaultHighlightColor;

    [Tooltip("Distancia mínima (en metros) entre el control y la muestra para considerar que el hover viene del rayo y no de la mano.")]
    [SerializeField] private float rayHoverMinimumDistance = DefaultRayHoverMinimumDistance;

    // Modified: brillo mientras la mano sostiene la muestra (feedback visual del agarre).
    [Tooltip("Color del brillo mientras la muestra está agarrada con la mano.")]
    [SerializeField] private Color heldGlowColor = DefaultHeldGlowColor;

    [Tooltip("Intensidad con la que el color de agarre tiñe la muestra (0 = sin cambio, 1 = color completo).")]
    [Range(0f, 1f)]
    [SerializeField] private float heldTintStrength = DefaultHeldTintStrength;

    [Header("Partículas de brillo (para que resalte en el espacio)")]
    [Tooltip("Partículas sutiles que rodean la muestra mientras está esperando a ser recogida.")]
    [SerializeField] private ParticleSystem idleSparkles;

    [Tooltip("Si está activo, las partículas también se ven en el menú inicial.")]
    [SerializeField] private bool showSparklesInMainMenu = false;

    [Header("Sonido (feedback sonoro)")]
    [Tooltip("AudioSource de la muestra que reproduce los sonidos.")]
    [SerializeField] private AudioSource sampleAudioSource;

    [Tooltip("Sonido al empezar a apuntar a la muestra con el rayo.")]
    [SerializeField] private AudioClip hoverClip;

    [Tooltip("Sonido al agarrar la muestra.")]
    [SerializeField] private AudioClip grabClip;

    [Tooltip("Sonido al chocar con una superficie o caerse.")]
    [SerializeField] private AudioClip impactClip;

    [Tooltip("Velocidad relativa mínima (m/s) del choque para que suene el impacto.")]
    [SerializeField] private float minimumImpactSpeed = DefaultMinimumImpactSpeed;

    [Tooltip("Velocidad relativa (m/s) a partir de la cual el impacto suena al volumen máximo.")]
    [SerializeField] private float maximumImpactSpeed = DefaultMaximumImpactSpeed;

    [Tooltip("Volumen del impacto más suave que llega a sonar.")]
    [Range(0f, 1f)]
    [SerializeField] private float minimumImpactVolume = DefaultMinimumImpactVolume;

    [Tooltip("Tiempo mínimo (en segundos) entre dos sonidos de impacto, para evitar repeticiones al rebotar.")]
    [SerializeField] private float impactCooldown = DefaultImpactCooldown;

    // ---------- Estado interno ----------

    // Momento en que sonó el último impacto.
    private float lastImpactTime = float.NegativeInfinity;

    private XRGrabInteractable grabInteractable;
    private Renderer[] sampleRenderers;

    // Color original de cada material (un renderer puede tener varios: vidrio, líquido, tapa...).
    private readonly Dictionary<Renderer, Color[]> originalBaseColors = new Dictionary<Renderer, Color[]>();
    private MaterialPropertyBlock propertyBlock;

    // Cantidad de rayos apuntando a la vez (pueden ser los dos controles).
    private int rayHoverCount;

    // Modified: true mientras una mano (no una ranura) sostiene la muestra.
    private bool isHeldByHand;

    // Último estado de partida conocido (para decidir si se muestran las partículas).
    private GameState currentGameState = GameState.MainMenu;

    // ---------- Propiedades públicas ----------

    /// <summary>Nombre visible de la muestra.</summary>
    public string DisplayName => displayName;

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        propertyBlock = new MaterialPropertyBlock();

        // Guardamos los renderers y su color original para poder restaurarlo al quitar el brillo.
        // Ignoramos los renderers de partículas para que el brillo solo afecte al modelo.
        sampleRenderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => !(r is ParticleSystemRenderer));
        foreach (Renderer sampleRenderer in sampleRenderers)
        {
            Material[] materials = sampleRenderer.sharedMaterials;
            Color[] baseColors = new Color[materials.Length];
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                Material material = materials[materialIndex];
                bool hasBaseColor = material != null && material.HasProperty(BaseColorPropertyId);
                baseColors[materialIndex] = hasBaseColor ? material.GetColor(BaseColorPropertyId) : Color.white;
            }
            originalBaseColors[sampleRenderer] = baseColors;
        }

        // Las partículas arrancan apagadas; se encienden según el estado de la partida.
        if (idleSparkles != null)
        {
            idleSparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void OnEnable()
    {
        // Nos suscribimos a los eventos de interacción del XR Interaction Toolkit.
        grabInteractable.hoverEntered.AddListener(OnHoverEntered);
        grabInteractable.hoverExited.AddListener(OnHoverExited);
        grabInteractable.selectEntered.AddListener(OnSelectEntered);
        grabInteractable.selectExited.AddListener(OnSelectExited);

        if (gameManager != null)
        {
            gameManager.StateChanged += OnGameStateChanged;
        }
    }

    private void OnDisable()
    {
        // Siempre nos desuscribimos para evitar llamadas a objetos destruidos.
        grabInteractable.hoverEntered.RemoveListener(OnHoverEntered);
        grabInteractable.hoverExited.RemoveListener(OnHoverExited);
        grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
        grabInteractable.selectExited.RemoveListener(OnSelectExited);

        if (gameManager != null)
        {
            gameManager.StateChanged -= OnGameStateChanged;
        }
    }

    private void Start()
    {
        if (gameManager == null)
        {
            Debug.LogError($"{name}: falta asignar el GameManager en el Inspector.", this);
            return;
        }

        // Aplicamos el estado actual (normalmente MainMenu: la muestra todavía no se puede tomar).
        OnGameStateChanged(gameManager.CurrentState);
    }

    // ---------- Eventos de física ----------

    // Se llama cuando la muestra choca con otra superficie (al caerse, golpearla o lanzarla).
    private void OnCollisionEnter(Collision collision)
    {
        float impactSpeed = collision.relativeVelocity.magnitude;
        bool isCoolingDown = Time.time - lastImpactTime < impactCooldown;
        if (impactSpeed < minimumImpactSpeed || isCoolingDown)
        {
            return;
        }

        lastImpactTime = Time.time;

        // El volumen crece con la fuerza del golpe: un roce suena suave y una caída fuerte, a tope.
        float impactStrength = Mathf.InverseLerp(minimumImpactSpeed, maximumImpactSpeed, impactSpeed);
        PlayClip(impactClip, Mathf.Lerp(minimumImpactVolume, 1f, impactStrength));
    }

    // ---------- Eventos de interacción ----------

    // Se llama cuando un interactor empieza a apuntar o acercarse a la muestra.
    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (!IsRayHover(args.interactorObject))
        {
            return;
        }

        rayHoverCount++;

        // Solo reaccionamos con el primer rayo, para no repetir sonido ni brillo.
        if (rayHoverCount == 1)
        {
            SetHighlighted(true);
            PlayClip(hoverClip);
            ReportPointedToUI(displayName); // Modified: conecta el apuntado con el texto del HUD.
        }
    }

    // Se llama cuando un interactor deja de apuntar a la muestra.
    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (!IsRayHover(args.interactorObject))
        {
            return;
        }

        rayHoverCount = Mathf.Max(0, rayHoverCount - 1);

        // Cuando ya no apunta ningún rayo, quitamos el brillo.
        if (rayHoverCount == 0)
        {
            SetHighlighted(false);
            ReportPointedToUI(null); // Modified: limpia el texto del HUD al dejar de apuntar.
        }
    }

    // Se llama cuando la muestra es seleccionada (agarrada por un control o tomada por una ranura).
    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        // Al agarrarla o encajarla en la bandeja ya no necesita llamar la atención.
        RefreshSparkles();

        // Modified: al tomarla ya no se está "apuntando", así que limpiamos el HUD y reiniciamos el conteo de rayos.
        rayHoverCount = 0;
        ReportPointedToUI(null);

        // Las ranuras de la bandeja también "seleccionan" la muestra; ese caso lo maneja SampleTray.
        if (args.interactorObject is XRSocketInteractor)
        {
            isHeldByHand = false; // Modified
            SetHighlighted(false);
            return;
        }

        // Modified: mientras la mano la sostiene, la muestra brilla con el color de agarre.
        isHeldByHand = true;
        SetHighlighted(false);
        PlayClip(grabClip);
    }

    // Se llama cuando la muestra se suelta o sale de una ranura.
    private void OnSelectExited(SelectExitEventArgs args)
    {
        RefreshSparkles();

        // Modified: al soltarla con la mano se apaga el brillo de agarre.
        if (!(args.interactorObject is XRSocketInteractor))
        {
            isHeldByHand = false;
            SetHighlighted(rayHoverCount > 0);
        }
    }

    // Habilita la muestra solo mientras se juega (en el menú no se puede tomar).
    private void OnGameStateChanged(GameState newState)
    {
        currentGameState = newState;
        RefreshSparkles();

        if (newState == GameState.Playing)
        {
            grabInteractable.enabled = true;
        }
        else if (newState == GameState.MainMenu)
        {
            grabInteractable.enabled = false;
            SetHighlighted(false);
        }
    }

    // ---------- Métodos públicos ----------

    /// <summary>
    /// Activa o desactiva el brillo de la muestra cambiando el color de sus materiales.
    /// Si la muestra está agarrada con la mano y se desactiva el resaltado, queda el brillo de agarre.
    /// </summary>
    public void SetHighlighted(bool isHighlighted)
    {
        // Modified: prioridad de brillos -> apuntado con rayo, luego agarre, luego color original.
        if (isHighlighted)
        {
            ApplyTint(highlightColor, FullTintStrength);
        }
        else if (isHeldByHand)
        {
            ApplyTint(heldGlowColor, heldTintStrength);
        }
        else
        {
            ApplyTint(Color.black, NoTintStrength);
        }
    }

    // ---------- Métodos privados ----------

    // Modified: tiñe los materiales hacia un color (strength 0 = original, 1 = color completo) sin tocar los materiales compartidos.
    private void ApplyTint(Color tintColor, float tintStrength)
    {
        if (sampleRenderers == null)
        {
            return;
        }

        foreach (Renderer sampleRenderer in sampleRenderers)
        {
            Color[] baseColors = originalBaseColors[sampleRenderer];
            for (int materialIndex = 0; materialIndex < baseColors.Length; materialIndex++)
            {
                // Usamos un MaterialPropertyBlock por material para no modificar los materiales compartidos del proyecto.
                sampleRenderer.GetPropertyBlock(propertyBlock, materialIndex);

                Color originalColor = baseColors[materialIndex];

                // Conservamos la transparencia original para que el vidrio siga viéndose como vidrio.
                Color tintedColor = Color.Lerp(originalColor, tintColor, tintStrength);
                tintedColor.a = originalColor.a;
                Color emissionColor = tintColor * tintStrength;

                propertyBlock.SetColor(BaseColorPropertyId, tintedColor);
                propertyBlock.SetColor(EmissionColorPropertyId, emissionColor);
                sampleRenderer.SetPropertyBlock(propertyBlock, materialIndex);
            }
        }
    }

    // Muestra las partículas solo si la muestra está libre (sin agarrar ni en la bandeja) y la partida lo permite.
    private void RefreshSparkles()
    {
        if (idleSparkles == null)
        {
            return;
        }

        bool isStateAllowed = currentGameState == GameState.Playing
                              || currentGameState == GameState.Paused
                              || (showSparklesInMainMenu && currentGameState == GameState.MainMenu);
        bool shouldEmit = isStateAllowed && !grabInteractable.isSelected;

        if (shouldEmit && !idleSparkles.isPlaying)
        {
            idleSparkles.Play();
        }
        else if (!shouldEmit && idleSparkles.isPlaying)
        {
            // Dejamos que las partículas ya emitidas terminen su vida para que no desaparezcan de golpe.
            idleSparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // Determina si el hover viene del rayo lejano de un control (y no de una ranura o de la mano).
    private bool IsRayHover(IXRInteractor interactor)
    {
        // Las ranuras de la bandeja no cuentan como "apuntar".
        if (interactor is XRSocketInteractor)
        {
            return false;
        }

        // Si el control está lejos de la muestra, el hover proviene del rayo.
        float distanceToInteractor = Vector3.Distance(interactor.transform.position, transform.position);
        return distanceToInteractor >= rayHoverMinimumDistance;
    }

    // Modified: informa al GameManager qué muestra apunta el rayo (o null) para que la UI lo muestre en el HUD.
    private void ReportPointedToUI(string pointedSampleName)
    {
        if (gameManager != null)
        {
            gameManager.ReportPointedSample(pointedSampleName);
        }
    }

    // Reproduce un sonido una sola vez si hay AudioSource y clip asignados.
    private void PlayClip(AudioClip clip, float volumeScale = 1f)
    {
        if (sampleAudioSource != null && clip != null)
        {
            sampleAudioSource.PlayOneShot(clip, volumeScale);
        }
    }
}
