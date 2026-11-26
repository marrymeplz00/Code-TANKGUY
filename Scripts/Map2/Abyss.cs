using Unity.Netcode;
using UnityEngine;

public class Abyss : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        TankMovementNetwork tank = other.GetComponentInParent<TankMovementNetwork>();

        if (tank == null)
            return;

        NetworkObject networkObject = tank.GetComponent<NetworkObject>();

        if (networkObject == null)
            return;

        Map2Manager map2Manager = FindFirstObjectByType<Map2Manager>();

        if (map2Manager == null)
        {
            Debug.LogError("Abyss: ไม่พบ Map2Manager!");

            return;
        }

        ulong clientId = networkObject.OwnerClientId;

        Debug.Log("Abyss: Player " + clientId + " ตกแมพ!"
        );

        map2Manager.EliminatePlayer(clientId);
    }
}