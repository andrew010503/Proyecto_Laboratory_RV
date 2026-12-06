using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Corrige el XR Interaction Simulator después de recargar la escena (Reiniciar / Volver al menú).
/// El simulador se crea automáticamente con DontDestroyOnLoad y guarda referencias a los
/// controles de la escena anterior; al recargar, esas referencias quedan destruidas y los
/// controles simulados dejan de moverse/apuntar. Este componente las vuelve a asignar
/// con los controles y manos de la escena actual.
/// </summary>
public class XRSimulatorReferenceRefresher : MonoBehaviour
{
    [Tooltip("XR Input Modality Manager del XR Origin. Si se deja vacío, se busca en la escena.")]
    [SerializeField] private XRInputModalityManager inputModalityManager;

    private void Start()
    {
        RefreshSimulatorReferences();
    }

    /// <summary>
    /// Reasigna al simulador XR los transforms de controles y manos de la escena actual.
    /// No hace nada si el simulador no está activo (por ejemplo, con un visor real).
    /// </summary>
    public void RefreshSimulatorReferences()
    {
        XRInteractionSimulator simulator = XRInteractionSimulator.instance;
        if (simulator == null)
        {
            return;
        }

        if (inputModalityManager == null)
        {
            inputModalityManager = FindFirstObjectByType<XRInputModalityManager>();
        }

        if (inputModalityManager == null)
        {
            Debug.LogWarning($"{name}: no se encontró un XR Input Modality Manager; no se pudo actualizar el simulador XR.", this);
            return;
        }

        Transform leftController = FindControllerPoseTransform(inputModalityManager.leftController);
        Transform rightController = FindControllerPoseTransform(inputModalityManager.rightController);
        Transform leftHandAim = FindHandAimTransform(inputModalityManager.leftHand);
        Transform rightHandAim = FindHandAimTransform(inputModalityManager.rightHand);

        if (leftController != null) simulator.leftControllerTransform = leftController;
        if (rightController != null) simulator.rightControllerTransform = rightController;
        if (leftHandAim != null) simulator.leftHandAimTransform = leftHandAim;
        if (rightHandAim != null) simulator.rightHandAimTransform = rightHandAim;
    }

    // Igual que el simulador: el transform del control es el que tiene el TrackedPoseDriver.
    private static Transform FindControllerPoseTransform(GameObject controllerRoot)
    {
        if (controllerRoot == null)
        {
            return null;
        }

        TrackedPoseDriver trackedPoseDriver = controllerRoot.GetComponentInChildren<TrackedPoseDriver>(true);
        return trackedPoseDriver != null ? trackedPoseDriver.transform : null;
    }

    // Igual que el simulador: el origen del rayo lejano del Near-Far Interactor de la mano.
    private static Transform FindHandAimTransform(GameObject handRoot)
    {
        if (handRoot == null)
        {
            return null;
        }

        foreach (NearFarInteractor interactor in handRoot.GetComponentsInChildren<NearFarInteractor>(true))
        {
            var farCaster = interactor.farInteractionCaster;
            if (farCaster != null && farCaster.castOrigin != null)
            {
                return farCaster.castOrigin;
            }
        }

        return null;
    }
}
