using UnityEngine;

/// <summary>
/// Aro indicador que se coloca debajo de la bandeja.
/// Se expande y se desvanece en bucle (como una onda) para indicar al jugador
/// dónde debe depositar las muestras. Solo se muestra mientras se juega
/// y se oculta cuando la bandeja ya tiene todas las muestras.
/// </summary>
[RequireComponent(typeof(Renderer))]
public class TrayIndicatorRing : MonoBehaviour
{
    // ---------- Constantes ----------

    // Propiedad de color de los shaders de URP (Lit y Unlit).
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

    // Valores por defecto del Inspector.
    private const float DefaultPulseDurationSeconds = 1.6f;
    private const float DefaultStartScaleMultiplier = 0.85f;
    private const float DefaultEndScaleMultiplier = 1.25f;
    private const float DefaultMaxAlpha = 1f;
    private const float DefaultFadeInPortion = 0.15f;
    private const float MinimumPulseDurationSeconds = 0.1f;

    // ---------- Configuración (Inspector) ----------

    [Header("Referencias")]
    [Tooltip("GameManager de la escena. Se usa para mostrar el aro solo durante la partida.")]
    [SerializeField] private GameManager gameManager;

    [Header("Animación de expansión")]
    [Tooltip("Duración en segundos de cada pulso (de pequeño a grande).")]
    [SerializeField] private float pulseDurationSeconds = DefaultPulseDurationSeconds;

    [Tooltip("Escala al inicio del pulso, relativa a la escala original del aro.")]
    [SerializeField] private float startScaleMultiplier = DefaultStartScaleMultiplier;

    [Tooltip("Escala al final del pulso, relativa a la escala original del aro.")]
    [SerializeField] private float endScaleMultiplier = DefaultEndScaleMultiplier;

    [Tooltip("Opacidad máxima del aro durante el pulso.")]
    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = DefaultMaxAlpha;

    [Tooltip("Parte del pulso (0-1) que tarda en aparecer antes de empezar a desvanecerse.")]
    [Range(0.01f, 0.9f)]
    [SerializeField] private float fadeInPortion = DefaultFadeInPortion;

    [Header("Visibilidad")]
    [Tooltip("Si está activo, el aro solo se ve mientras la partida está en curso.")]
    [SerializeField] private bool showOnlyWhilePlaying = true;

    [Tooltip("Si está activo, el aro se oculta cuando la bandeja tiene todas las muestras requeridas.")]
    [SerializeField] private bool hideWhenTrayIsFull = true;

    // ---------- Estado interno ----------

    private Renderer ringRenderer;
    private MaterialPropertyBlock propertyBlock;
    private Vector3 originalScale;
    private Color originalColor = Color.white;
    private float pulseTimer;
    private bool isTrayFull;

    // ---------- Ciclo de vida de Unity ----------

    private void OnValidate()
    {
        pulseDurationSeconds = Mathf.Max(MinimumPulseDurationSeconds, pulseDurationSeconds);
    }

    private void Awake()
    {
        ringRenderer = GetComponent<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
        originalScale = transform.localScale;

        Material material = ringRenderer.sharedMaterial;
        if (material != null && material.HasProperty(BaseColorPropertyId))
        {
            originalColor = material.GetColor(BaseColorPropertyId);
        }
    }

    private void OnEnable()
    {
        if (gameManager == null)
        {
            return;
        }

        gameManager.StateChanged += OnGameStateChanged;
        gameManager.CollectedCountChanged += OnCollectedCountChanged;
    }

    private void OnDisable()
    {
        if (gameManager == null)
        {
            return;
        }

        gameManager.StateChanged -= OnGameStateChanged;
        gameManager.CollectedCountChanged -= OnCollectedCountChanged;
    }

    private void Start()
    {
        if (gameManager == null)
        {
            Debug.LogWarning($"{name}: no hay GameManager asignado; el aro se animará siempre.", this);
            return;
        }

        isTrayFull = gameManager.CollectedSampleCount >= gameManager.RequiredSampleCount;
        RefreshVisibility();
    }

    private void Update()
    {
        if (!ringRenderer.enabled)
        {
            return;
        }

        // Progreso del pulso actual (0 = inicio, 1 = final), repitiéndose en bucle.
        pulseTimer = (pulseTimer + Time.deltaTime) % pulseDurationSeconds;
        float pulseProgress = pulseTimer / pulseDurationSeconds;

        // Expansión suave desde la escala inicial hasta la final.
        float easedProgress = 1f - Mathf.Pow(1f - pulseProgress, 2f);
        float scaleMultiplier = Mathf.Lerp(startScaleMultiplier, endScaleMultiplier, easedProgress);
        transform.localScale = originalScale * scaleMultiplier;

        // Aparece rápido al inicio y se desvanece mientras se expande.
        float alpha = pulseProgress < fadeInPortion
            ? Mathf.InverseLerp(0f, fadeInPortion, pulseProgress)
            : 1f - Mathf.InverseLerp(fadeInPortion, 1f, pulseProgress);

        ApplyAlpha(alpha * maxAlpha);
    }

    // ---------- Eventos del GameManager ----------

    private void OnGameStateChanged(GameState newState)
    {
        RefreshVisibility();
    }

    private void OnCollectedCountChanged(int collectedCount, int requiredCount)
    {
        isTrayFull = collectedCount >= requiredCount;
        RefreshVisibility();
    }

    // ---------- Métodos públicos ----------

    /// <summary>
    /// Muestra u oculta el aro manualmente. Al mostrarse, el pulso empieza desde el inicio.
    /// </summary>
    public void SetRingVisible(bool isVisible)
    {
        if (isVisible && !ringRenderer.enabled)
        {
            pulseTimer = 0f;
        }

        ringRenderer.enabled = isVisible;

        if (!isVisible)
        {
            transform.localScale = originalScale;
        }
    }

    // ---------- Métodos privados ----------

    // Decide si el aro debe verse según el estado de la partida y de la bandeja.
    private void RefreshVisibility()
    {
        if (gameManager == null)
        {
            return;
        }

        bool isStateAllowed = !showOnlyWhilePlaying || gameManager.CurrentState == GameState.Playing;
        bool isTrayAllowed = !hideWhenTrayIsFull || !isTrayFull;
        SetRingVisible(isStateAllowed && isTrayAllowed);
    }

    // Cambia la opacidad del aro sin modificar el material compartido.
    private void ApplyAlpha(float alpha)
    {
        ringRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorPropertyId, new Color(originalColor.r, originalColor.g, originalColor.b, originalColor.a * alpha));
        ringRenderer.SetPropertyBlock(propertyBlock);
    }
}
