using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Ranura de la bandeja asignada a una muestra concreta.
/// - Muestra un "fantasma" semitransparente con la forma y el color de su muestra, en la posición exacta donde encaja.
/// - Filtra el XRSocketInteractor para que solo acepte su muestra (las demás no encajan aquí).
/// - Permite forzar el encaje desde TraySnapZone cuando la muestra toca la bandeja, aunque la mano la siga sosteniendo.
/// Debe estar en el mismo GameObject que el XRSocketInteractor de la ranura.
/// </summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class TraySlot : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    // ---------- Constantes ----------

    private const string GhostObjectName = "Ghost";
    private const float DefaultGhostPulseSpeed = 2.5f;
    private const float DefaultGhostPulseMinimumAlphaFactor = 0.45f;
    private const float HalfFactor = 0.5f;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static readonly Color DefaultGhostColor = new Color(1f, 1f, 1f, 0.35f);

    // ---------- Configuración (Inspector) ----------

    [Header("Muestra asignada")]
    [Tooltip("Única muestra que puede encajar en esta ranura.")]
    [SerializeField] private CollectibleSample expectedSample;

    [Header("Fantasma (guía visual)")]
    [Tooltip("Material transparente que se usa para dibujar el fantasma.")]
    [SerializeField] private Material ghostMaterial;

    [Tooltip("Color del fantasma (el alfa define su transparencia máxima).")]
    [SerializeField] private Color ghostColor = DefaultGhostColor;

    [Tooltip("Velocidad del pulso de transparencia del fantasma.")]
    [SerializeField] private float ghostPulseSpeed = DefaultGhostPulseSpeed;

    [Tooltip("Fracción del alfa máximo en el punto más tenue del pulso.")]
    [Range(0f, 1f)]
    [SerializeField] private float ghostPulseMinimumAlphaFactor = DefaultGhostPulseMinimumAlphaFactor;

    // ---------- Estado interno ----------

    private XRSocketInteractor socket;
    private GameObject ghostRoot;
    private readonly List<Renderer> ghostRenderers = new List<Renderer>();
    private MaterialPropertyBlock ghostPropertyBlock;

    // Tras sacar la muestra de la ranura, no se vuelve a encajar sola hasta que salga de la zona de la bandeja.
    private bool isAutoSnapBlocked;

    // ---------- Propiedades públicas ----------

    /// <summary>Muestra que corresponde a esta ranura.</summary>
    public CollectibleSample ExpectedSample => expectedSample;

    /// <summary>Indica a XRI que este filtro está activo.</summary>
    public bool canProcess => isActiveAndEnabled;

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
        ghostPropertyBlock = new MaterialPropertyBlock();
        CreateGhost();
    }

    private void OnEnable()
    {
        socket.hoverFilters.Add(this);
        socket.selectFilters.Add(this);
        socket.selectEntered.AddListener(OnSlotSelectEntered);
        socket.selectExited.AddListener(OnSlotSelectExited);
        RefreshGhostVisibility();
    }

    private void OnDisable()
    {
        socket.hoverFilters.Remove(this);
        socket.selectFilters.Remove(this);
        socket.selectEntered.RemoveListener(OnSlotSelectEntered);
        socket.selectExited.RemoveListener(OnSlotSelectExited);
    }

    private void Update()
    {
        if (ghostRoot == null || !ghostRoot.activeSelf)
        {
            return;
        }

        // Pulso suave de transparencia para que el fantasma llame la atención sin molestar.
        float pulse = (Mathf.Sin(Time.time * ghostPulseSpeed) + 1f) * HalfFactor;
        ApplyGhostAlphaFactor(Mathf.Lerp(ghostPulseMinimumAlphaFactor, 1f, pulse));
    }

    // ---------- Filtros de XRI ----------

    /// <summary>Solo permite que la muestra asignada haga hover sobre la ranura.</summary>
    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        return IsExpectedSample(interactable.transform);
    }

    /// <summary>Solo permite que la muestra asignada encaje en la ranura.</summary>
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return IsExpectedSample(interactable.transform);
    }

    // ---------- Métodos públicos ----------

    /// <summary>
    /// Intenta encajar la muestra en la ranura de inmediato, soltándola de la mano si es necesario.
    /// Devuelve true si la muestra quedó encajada.
    /// </summary>
    public bool TrySnap(CollectibleSample sample)
    {
        if (sample == null || sample != expectedSample || isAutoSnapBlocked)
        {
            return false;
        }

        if (!socket.isActiveAndEnabled || !socket.socketActive || socket.hasSelection)
        {
            return false;
        }

        XRGrabInteractable grabInteractable = sample.GetComponent<XRGrabInteractable>();
        XRInteractionManager interactionManager = socket.interactionManager;
        if (grabInteractable == null || !grabInteractable.isActiveAndEnabled || interactionManager == null)
        {
            return false;
        }

        // "Unconditionally" omite la regla del socket que impide tomar objetos sostenidos por la mano;
        // el manager suelta primero la muestra de la mano y luego la encaja en la ranura.
        interactionManager.SelectEnterUnconditionally((IXRSelectInteractor)socket, (IXRSelectInteractable)grabInteractable);
        return socket.IsSelecting((IXRSelectInteractable)grabInteractable);
    }

    /// <summary>
    /// Avisa que la muestra salió de la zona de la bandeja: vuelve a habilitar el encaje automático.
    /// </summary>
    public void NotifySampleLeftZone(CollectibleSample sample)
    {
        if (sample == expectedSample)
        {
            isAutoSnapBlocked = false;
        }
    }

    // ---------- Eventos del socket ----------

    private void OnSlotSelectEntered(SelectEnterEventArgs args)
    {
        isAutoSnapBlocked = false;
        RefreshGhostVisibility();
    }

    private void OnSlotSelectExited(SelectExitEventArgs args)
    {
        // Si el jugador saca la muestra, evitamos que se vuelva a encajar mientras sigue tocando la bandeja.
        if (!args.isCanceled)
        {
            isAutoSnapBlocked = true;
        }

        RefreshGhostVisibility();
    }

    // ---------- Métodos privados ----------

    private bool IsExpectedSample(Transform interactableTransform)
    {
        return expectedSample != null && interactableTransform == expectedSample.transform;
    }

    // Construye el fantasma copiando las mallas de la muestra asignada, en la pose que tendrá al encajar.
    private void CreateGhost()
    {
        if (expectedSample == null || ghostMaterial == null)
        {
            Debug.LogWarning($"{name}: falta asignar la muestra o el material del fantasma; no se mostrará la guía.", this);
            return;
        }

        ghostRoot = new GameObject(GhostObjectName);
        ghostRoot.transform.SetParent(transform, false);

        Transform sampleRoot = expectedSample.transform;
        foreach (MeshFilter sourceMeshFilter in expectedSample.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer sourceRenderer = sourceMeshFilter.GetComponent<MeshRenderer>();
            Mesh sourceMesh = sourceMeshFilter.sharedMesh;
            if (sourceRenderer == null || sourceMesh == null)
            {
                continue;
            }

            GameObject ghostPart = new GameObject(sourceMeshFilter.name);
            Transform ghostPartTransform = ghostPart.transform;
            ghostPartTransform.SetParent(ghostRoot.transform, false);

            // El socket coloca el pivote de la muestra en la ranura, así que copiamos la pose relativa al pivote.
            Transform sourceTransform = sourceMeshFilter.transform;
            ghostPartTransform.localPosition = sampleRoot.InverseTransformPoint(sourceTransform.position);
            ghostPartTransform.localRotation = Quaternion.Inverse(sampleRoot.rotation) * sourceTransform.rotation;
            ghostPartTransform.localScale = DivideScale(sourceTransform.lossyScale, sampleRoot.lossyScale);

            ghostPart.AddComponent<MeshFilter>().sharedMesh = sourceMesh;
            MeshRenderer ghostRenderer = ghostPart.AddComponent<MeshRenderer>();
            Material[] ghostMaterials = new Material[sourceMesh.subMeshCount];
            for (int materialIndex = 0; materialIndex < ghostMaterials.Length; materialIndex++)
            {
                ghostMaterials[materialIndex] = ghostMaterial;
            }
            ghostRenderer.sharedMaterials = ghostMaterials;
            ghostRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ghostRenderer.receiveShadows = false;
            ghostRenderers.Add(ghostRenderer);
        }

        ApplyGhostAlphaFactor(1f);
    }

    // El fantasma solo se ve mientras la ranura está vacía.
    private void RefreshGhostVisibility()
    {
        if (ghostRoot != null)
        {
            ghostRoot.SetActive(!socket.hasSelection);
        }
    }

    // Aplica el color del fantasma con un factor sobre su alfa, sin modificar el material compartido.
    private void ApplyGhostAlphaFactor(float alphaFactor)
    {
        Color pulsedColor = new Color(ghostColor.r, ghostColor.g, ghostColor.b, ghostColor.a * alphaFactor);
        ghostPropertyBlock.SetColor(BaseColorPropertyId, pulsedColor);
        foreach (Renderer ghostRenderer in ghostRenderers)
        {
            ghostRenderer.SetPropertyBlock(ghostPropertyBlock);
        }
    }

    private static Vector3 DivideScale(Vector3 scale, Vector3 divisor)
    {
        return new Vector3(scale.x / divisor.x, scale.y / divisor.y, scale.z / divisor.z);
    }
}
