using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class FallingPlatformNetwork : NetworkBehaviour
{
    [SerializeField] private float disappearDelay = 0.5f;

    private bool triggered = false;

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer)
            return;

        if (triggered)
            return;

        TankMovementNetwork tank = other.GetComponentInParent<TankMovementNetwork>();

        if (tank == null)
            return;

        triggered = true;

        StartCoroutine(DisappearCoroutine());
    }

    private IEnumerator DisappearCoroutine()
    {
        yield return new WaitForSeconds(disappearDelay);

        HidePlatformClientRpc();
    }

    [ClientRpc]
    private void HidePlatformClientRpc()
    {
        gameObject.SetActive(false);
    }
}