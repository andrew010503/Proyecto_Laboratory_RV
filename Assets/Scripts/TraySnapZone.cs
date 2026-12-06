using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zona trigger que cubre la bandeja. En cuanto una muestra la toca (aunque la mano la siga sosteniendo),
/// la encaja automáticamente en la ranura que le corresponde. Así no hace falta apuntar con precisión al socket.
/// Debe estar en un GameObject con un Collider marcado como trigger.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TraySnapZone : MonoBehaviour
{
    // ---------- Configuración (Inspector) ----------

    [Tooltip("GameManager de la escena (el encaje automático solo funciona durante la partida).")]
    [SerializeField] private GameManager gameManager;

    [Tooltip("Ranuras de la bandeja, cada una con su muestra asignada.")]
    [SerializeField] private List<TraySlot> traySlots = new List<TraySlot>();

    // ---------- Ciclo de vida de Unity ----------

    private void Awake()
    {
        Collider zoneCollider = GetComponent<Collider>();
        if (!zoneCollider.isTrigger)
        {
            Debug.LogWarning($"{name}: el Collider de la zona debe ser trigger; se activa automáticamente.", this);
            zoneCollider.isTrigger = true;
        }
    }

    // Se llama en cada paso de física mientras un collider está dentro de la zona.
    private void OnTriggerStay(Collider other)
    {
        if (gameManager == null || gameManager.CurrentState != GameState.Playing)
        {
            return;
        }

        CollectibleSample sample = GetSample(other);
        TraySlot matchingSlot = FindSlotFor(sample);
        if (matchingSlot != null)
        {
            matchingSlot.TrySnap(sample);
        }
    }

    // Se llama cuando un collider sale de la zona.
    private void OnTriggerExit(Collider other)
    {
        CollectibleSample sample = GetSample(other);
        TraySlot matchingSlot = FindSlotFor(sample);
        if (matchingSlot != null)
        {
            matchingSlot.NotifySampleLeftZone(sample);
        }
    }

    // ---------- Métodos privados ----------

    // Obtiene la muestra a la que pertenece el collider (o null si no es una muestra).
    private static CollectibleSample GetSample(Collider other)
    {
        return other.attachedRigidbody != null
            ? other.attachedRigidbody.GetComponent<CollectibleSample>()
            : other.GetComponentInParent<CollectibleSample>();
    }

    private TraySlot FindSlotFor(CollectibleSample sample)
    {
        if (sample == null)
        {
            return null;
        }

        foreach (TraySlot traySlot in traySlots)
        {
            if (traySlot != null && traySlot.ExpectedSample == sample)
            {
                return traySlot;
            }
        }

        return null;
    }
}
