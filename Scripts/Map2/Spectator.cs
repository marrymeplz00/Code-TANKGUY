using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Cinemachine;

public class Spectator : NetworkBehaviour
{
    private CinemachineVirtualCamera virtualCamera;

    private bool spectatorMode = false;

    private Transform currentTarget;

    private void Start()
    {
        if (!IsOwner)
            return;

        StartCoroutine(FindCamera());
    }

    // ค้นหาหกล้อง
    private IEnumerator FindCamera()
    {
        float timer = 0f;

        while (virtualCamera == null)
        {
            virtualCamera = FindFirstObjectByType<CinemachineVirtualCamera>();

            if (virtualCamera != null)
                yield break;

            timer += Time.deltaTime;

            if (timer >= 5f)
            {
                Debug.LogError("Spectator: ไม่พบ Cinemachine Virtual Camera!");
                yield break;
            }

            yield return null;
        }
    }

    // กลายเป็นคนดู
    public void StartSpectator()
    {
        if (!IsOwner)
            return;

        if (spectatorMode)
            return;

        spectatorMode = true;

        StartCoroutine(SpectatorLoop());
    }

    private IEnumerator SpectatorLoop()
    {
        while (virtualCamera == null)
        {
            virtualCamera = FindFirstObjectByType<CinemachineVirtualCamera>();
            yield return null;
        }

        while (spectatorMode)
        {
            Transform aliveTank = FindAliveTank();

            if (aliveTank != null)
            {
                if (currentTarget != aliveTank)
                {
                    currentTarget = aliveTank;

                    virtualCamera.Follow = currentTarget;
                    virtualCamera.LookAt = currentTarget;

                    Debug.Log("Spectator กำลังดู " + currentTarget.name);
                }
            }
            else
            {
                virtualCamera.Follow = null;
                virtualCamera.LookAt = null;
            }

            yield return new WaitForSeconds(0.5f);
        }
    }

    // หาผู้เล่น(รถถัง)ที่มีชีวิตอยู่
    private Transform FindAliveTank()
    {
        Map2Manager map2Manager = FindFirstObjectByType<Map2Manager>();

        if (map2Manager == null)
            return null;

        TankMovementNetwork[] tanks = FindObjectsByType<TankMovementNetwork>(FindObjectsSortMode.None);

        foreach (TankMovementNetwork tank in tanks)
        {
            NetworkObject networkObject = tank.GetComponent<NetworkObject>();

            if (networkObject == null)
                continue;

            if (!networkObject.IsSpawned)
                continue;

            if (networkObject.OwnerClientId == OwnerClientId)
                continue;

            if (!map2Manager.IsPlayerAlive(networkObject.OwnerClientId))
                continue;

            return tank.transform;
        }

        return null;
    }

    // เลิกเป็นคนดู
    public void StopSpectator()
    {
        if (!IsOwner)
            return;

        spectatorMode = false;

        currentTarget = null;

        if (virtualCamera != null)
        {
            virtualCamera.Follow = null;
            virtualCamera.LookAt = null;
        }
    }
}