using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Activa el Foveated Rendering (API SRP de OpenXR) al iniciar la escena.
/// Reduce la resolución de render en la periferia de la vista, donde el ojo no la percibe,
/// y así libera GPU en el visor. Requiere la feature "Foveated Rendering" de OpenXR
/// con el método "Foveated rendering (SRP API)". En el Editor o sin visor no hace nada.
/// </summary>
public class FoveatedRenderingController : MonoBehaviour
{
    // ---------- Constantes ----------

    // 0 = apagado, 1 = máximo. En Meta Quest se traduce a niveles discretos (Low/Medium/High).
    private const float DefaultFoveationLevel = 0.75f;
    private const float FoveationDisabledLevel = 0f;

    // ---------- Configuración (Inspector) ----------

    [Tooltip("Intensidad de la foveación (0 = apagada, 1 = máxima). Valores altos ahorran más GPU pero la periferia se ve más borrosa.")]
    [Range(0f, 1f)]
    [SerializeField] private float foveationLevel = DefaultFoveationLevel;

    [Tooltip("Si el visor tiene seguimiento ocular y el usuario da permiso, la zona nítida sigue la mirada. Si no, se usa foveación fija.")]
    [SerializeField] private bool allowGazeBasedFoveation = false;

    // ---------- Estado interno ----------

    private readonly List<XRDisplaySubsystem> displaySubsystems = new List<XRDisplaySubsystem>();

    // ---------- Ciclo de vida de Unity ----------

    private void Start()
    {
        ApplyFoveation(foveationLevel);
    }

    // ---------- Métodos públicos ----------

    /// <summary>
    /// Aplica una intensidad de foveación (0-1) al display XR activo.
    /// Devuelve false si no hay un display XR en ejecución (por ejemplo, en el Editor sin visor).
    /// </summary>
    public bool ApplyFoveation(float level)
    {
        foveationLevel = Mathf.Clamp01(level);

        SubsystemManager.GetSubsystems(displaySubsystems);
        bool hasAppliedToAnyDisplay = false;

        foreach (XRDisplaySubsystem displaySubsystem in displaySubsystems)
        {
            if (!displaySubsystem.running)
            {
                continue;
            }

            displaySubsystem.foveatedRenderingFlags = allowGazeBasedFoveation
                ? XRDisplaySubsystem.FoveatedRenderingFlags.GazeAllowed
                : XRDisplaySubsystem.FoveatedRenderingFlags.None;
            displaySubsystem.foveatedRenderingLevel = foveationLevel;
            hasAppliedToAnyDisplay = true;
        }

        return hasAppliedToAnyDisplay;
    }

    /// <summary>Desactiva por completo la foveación.</summary>
    public void DisableFoveation()
    {
        ApplyFoveation(FoveationDisabledLevel);
    }
}
