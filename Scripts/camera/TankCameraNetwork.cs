using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Cinemachine;
using UnityEngine.SceneManagement;

public class TankCameraNetwork : NetworkBehaviour
{
    [Header("Camera Target")]
    [SerializeField] private Transform cameraTarget;

    private CinemachineVirtualCamera virtualCamera;
    private Coroutine setupCoroutine;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
            return;

        SceneManager.sceneLoaded += OnSceneLoaded;
        setupCoroutine = StartCoroutine(SetupCamera());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsOwner)
            return;

        Debug.Log($"TankCameraNetwork: Scene Loaded = {scene.name}");

        if (setupCoroutine != null)
            StopCoroutine(setupCoroutine);

        setupCoroutine = StartCoroutine(SetupCamera());
    }

    private IEnumerator SetupCamera()
    {
        float timer = 0f;

        while (true)
        {
            virtualCamera = FindFirstObjectByType<CinemachineVirtualCamera>();

            if (virtualCamera != null)
                break;

            timer += Time.deltaTime;

            if (timer >= 5f)
            {
                Debug.LogError("TankCameraNetwork: ไม่พบ Cinemachine Virtual Camera!");
                yield break;
            }

            yield return null;
        }

        if (cameraTarget == null)
        {
            Debug.LogError("TankCameraNetwork: ยังไม่ได้ใส่ Camera Target!");
            yield break;
        }

        yield return null;

        virtualCamera.Follow = cameraTarget;
        virtualCamera.LookAt = cameraTarget;

        Debug.Log($"========== CAMERA SETUP ==========\n" +
                  $"Client: {OwnerClientId}\n" +
                  $"Scene: {SceneManager.GetActiveScene().name}\n" +
                  $"Tank: {gameObject.name}\n" +
                  $"Camera: {virtualCamera.name}\n" +
                  $"Target: {cameraTarget.name}\n" +
                  $"==================================");
    }

    public override void OnNetworkDespawn()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (setupCoroutine != null)
        {
            StopCoroutine(setupCoroutine);
            setupCoroutine = null;
        }

        if (virtualCamera != null && IsOwner)
        {
            virtualCamera.Follow = null;
            virtualCamera.LookAt = null;
        }

        base.OnNetworkDespawn();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}