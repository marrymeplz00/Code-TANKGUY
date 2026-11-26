using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class TankStunNetwork : NetworkBehaviour
{
    private bool isStunned;

    public bool IsStunned => isStunned;

    public void Stun(float duration)
    {
        if (!IsServer)
            return;

        StopAllCoroutines();

        StartCoroutine(StunCoroutine(duration));
    }

    private IEnumerator StunCoroutine(float duration)
    {
        isStunned = true;

        SetStunClientRpc(true);

        yield return new WaitForSeconds(duration);

        isStunned = false;

        SetStunClientRpc(false);
    }

    [ClientRpc]
    private void SetStunClientRpc(bool stunned)
    {
        isStunned = stunned;
    }
}