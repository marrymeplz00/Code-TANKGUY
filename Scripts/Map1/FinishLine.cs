using Unity.Netcode;
using UnityEngine;

public class FinishLine : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        TankMovementNetwork tank = other.GetComponentInParent<TankMovementNetwork>();

        if (tank == null)
        {
            Debug.Log("FinishLine: Object ที่ชนไม่ใช่ Tank");

            return;
        }

        NetworkObject networkObject = tank.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Debug.LogError("FinishLine: Tank ไม่มี NetworkObject!");

            return;
        }

        RaceManager raceManager = FindFirstObjectByType<RaceManager>();

        if (raceManager == null)
        {
            Debug.LogError("FinishLine: ไม่พบ RaceManager ใน Scene!");

            return;
        }

        Debug.Log("FinishLine: Player " + networkObject.OwnerClientId + " ถึงเส้นชัย!");

        raceManager.PlayerReachedFinish(networkObject.OwnerClientId);
    }
}