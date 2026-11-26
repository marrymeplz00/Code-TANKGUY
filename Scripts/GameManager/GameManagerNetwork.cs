using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManagerNetwork : NetworkBehaviour
{
    public static GameManagerNetwork Instance { get; private set; }

    [Header("Player")]
    [SerializeField] private GameObject tankPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Header("HP Box")]
    [SerializeField] private GameObject hpBoxPrefab;
    [SerializeField] private float spawnInterval = 15f;
    [SerializeField] private float spawnRadius = 15f;

    public NetworkList<PlayerData> LobbyPlayers { get; private set; }
    public NetworkList<NetworkObjectReference> allPlayers = new();

    private Coroutine hpBoxCoroutine;

    // เก็บข้อมูลผู้เล่นระหว่างเปลี่ยน Scene
    private static readonly Dictionary<ulong, PlayerData> playerInfoCache = new Dictionary<ulong, PlayerData>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("GameManagerNetwork ซ้ำ! กำลัง Destroy ตัวที่ซ้ำ");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        LobbyPlayers = new NetworkList<PlayerData>();

        Debug.Log($"GameManagerNetwork Awake | Scene = {SceneManager.GetActiveScene().name}");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsServer)
            return;

        switch (scene.name)
        {
            case "Lobby":
                StartCoroutine(SetupLobby());
                break;

            case "Map1":
                StartCoroutine(SetupMap1());
                break;

            case "Map2":
                StartCoroutine(SetupMap2());
                break;
        }
    }

    // ชื่อผู้เล่น
    public string GetPlayerName(ulong clientId)
    {
        if (LobbyPlayers != null)
        {
            for (int i = 0; i < LobbyPlayers.Count; i++)
            {
                PlayerData data = LobbyPlayers[i];

                if (data.ClientId != clientId)
                    continue;

                string playerName = data.PlayerName.ToString().Trim();

                if (!string.IsNullOrWhiteSpace(playerName) && playerName != "Player")
                    return playerName;

                break;
            }
        }

        string cachedName = GetCachedPlayerName(clientId);

        if (!string.IsNullOrWhiteSpace(cachedName))
            return cachedName;

        Debug.LogWarning($"ไม่พบชื่อผู้เล่น ClientId {clientId}");

        return $"Player {clientId}";
    }

    public static string GetCachedPlayerName(ulong clientId)
    {
        if (!playerInfoCache.TryGetValue(clientId, out PlayerData data))
            return null;

        string playerName = data.PlayerName.ToString().Trim();

        if (string.IsNullOrWhiteSpace(playerName) || playerName == "Player")
            return null;

        return playerName;
    }

    // ล็อบบี้เกม
    private IEnumerator SetupLobby()
    {
        yield return null;
        yield return null;
        yield return null;

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("GameManagerNetwork: ไม่มี Spawn Points สำหรับ Lobby!");
            yield break;
        }

        if (NetworkManager.Singleton == null || tankPrefab == null)
        {
            Debug.LogError("SetupLobby: ไม่พบ NetworkManager หรือ Tank Prefab!");
            yield break;
        }

        if (tankPrefab.GetComponent<NetworkObject>() == null)
        {
            Debug.LogError("Tank Prefab ไม่มี NetworkObject!");
            yield break;
        }

        RestoreLobbyPlayers();

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            SpawnPlayerIfNeeded(clientId);
        }

        if (hpBoxCoroutine != null)
            StopCoroutine(hpBoxCoroutine);

        hpBoxCoroutine = StartCoroutine(SpawnHPBoxRoutine());

        Debug.Log("Lobby Setup สำเร็จ");
    }

    private void RestoreLobbyPlayers()
    {
        if (!IsServer || NetworkManager.Singleton == null || LobbyPlayers == null)
            return;

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (playerInfoCache.TryGetValue(clientId, out PlayerData cachedData))
            {
                UpsertLobbyPlayer(cachedData);
            }
            else
            {
                PlayerData defaultData = new PlayerData
                {
                    ClientId = clientId,
                    PlayerName = "Player",
                    PlayerColor = Color.white
                };

                playerInfoCache[clientId] = defaultData;
                UpsertLobbyPlayer(defaultData);
            }
        }

        for (int i = LobbyPlayers.Count - 1; i >= 0; i--)
        {
            bool connected = false;

            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (LobbyPlayers[i].ClientId == clientId)
                {
                    connected = true;
                    break;
                }
            }

            if (!connected)
                LobbyPlayers.RemoveAt(i);
        }
    }

    private void UpsertLobbyPlayer(PlayerData newData)
    {
        if (LobbyPlayers == null)
            return;

        for (int i = 0; i < LobbyPlayers.Count; i++)
        {
            if (LobbyPlayers[i].ClientId != newData.ClientId)
                continue;

            LobbyPlayers[i] = newData;
            return;
        }

        LobbyPlayers.Add(newData);
    }

    // MAP 1
    private IEnumerator SetupMap1()
    {
        yield return null;
        yield return null;
        yield return null;

        if (!IsServer || NetworkManager.Singleton == null)
            yield break;

        RaceManager raceManager = FindFirstObjectByType<RaceManager>();

        if (raceManager == null)
        {
            Debug.LogError("Map1: ไม่พบ RaceManager!");
            yield break;
        }

        Transform[] raceSpawnPoints = raceManager.GetSpawnPoints();

        if (raceSpawnPoints == null || raceSpawnPoints.Length == 0)
        {
            Debug.LogError("Map1: ไม่มี Race Spawn Points!");
            yield break;
        }

        var clients = NetworkManager.Singleton.ConnectedClientsIds;

        for (int i = 0; i < clients.Count; i++)
        {
            ulong clientId = clients[i];

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            {
                Debug.LogWarning($"Map1: ไม่พบ Client {clientId}");
                continue;
            }

            if (client.PlayerObject == null)
            {
                Debug.LogWarning($"Map1: Client {clientId} ไม่มี PlayerObject");
                continue;
            }

            Transform spawnPoint = raceSpawnPoints[i % raceSpawnPoints.Length];

            if (spawnPoint == null)
            {
                Debug.LogError($"Map1: Spawn Point {i % raceSpawnPoints.Length} เป็น NULL!");
                continue;
            }

            NetworkObject tank = client.PlayerObject;
            Vector3 spawnPosition = spawnPoint.position;
            Quaternion spawnRotation = spawnPoint.rotation;

            MoveTankToSpawn(tank, spawnPosition, spawnRotation);

            StartCoroutine(VerifyTankPosition(tank, clientId, spawnPosition, "MAP1"));
        }

        Debug.Log("Map1 Setup สำเร็จ");
    }

    // MAP 2
    private IEnumerator SetupMap2()
    {
        yield return null;
        yield return null;
        yield return null;

        if (!IsServer || NetworkManager.Singleton == null)
            yield break;

        Map2SpawnPoints map2Manager = FindFirstObjectByType<Map2SpawnPoints>();

        if (map2Manager == null)
        {
            Debug.LogError("Map2: ไม่พบ Map2SpawnPoints!");
            yield break;
        }

        Transform[] mapSpawnPoints = map2Manager.GetSpawnPoints();

        if (mapSpawnPoints == null || mapSpawnPoints.Length == 0)
        {
            Debug.LogError("Map2: ไม่มี Spawn Points!");
            yield break;
        }

        var clients = NetworkManager.Singleton.ConnectedClientsIds;

        for (int i = 0; i < clients.Count; i++)
        {
            ulong clientId = clients[i];

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            {
                Debug.LogWarning($"Map2: ไม่พบ Client {clientId}");
                continue;
            }

            if (client.PlayerObject == null)
            {
                Debug.LogWarning($"Map2: Client {clientId} ไม่มี PlayerObject");
                continue;
            }

            Transform spawnPoint = mapSpawnPoints[i % mapSpawnPoints.Length];

            if (spawnPoint == null)
            {
                Debug.LogError($"Map2: Spawn Point {i % mapSpawnPoints.Length} เป็น NULL!");
                continue;
            }

            NetworkObject tank = client.PlayerObject;
            Vector3 spawnPosition = spawnPoint.position;
            Quaternion spawnRotation = spawnPoint.rotation;

            MoveTankToSpawn(tank, spawnPosition, spawnRotation);

            Rigidbody rb = tank.GetComponent<Rigidbody>();

            if (rb != null)
                rb.Sleep();

            StartCoroutine(VerifyTankPosition(tank, clientId, spawnPosition, "MAP2"));
        }

        Debug.Log("Map2 Setup สำเร็จ");
    }

    private void MoveTankToSpawn(NetworkObject tank, Vector3 position, Quaternion rotation)
    {
        if (tank == null)
            return;

        Rigidbody rb = tank.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        tank.transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
    }

    // Network Connection
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer || NetworkManager.Singleton == null)
            return;

        NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;

        NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!IsServer)
            return;

        if (SceneManager.GetActiveScene().name != "Lobby")
            return;

        EnsureLobbyPlayer(clientId);
        StartCoroutine(SpawnPlayerDelayed(clientId));
    }

    private void EnsureLobbyPlayer(ulong clientId)
    {
        if (!IsServer || LobbyPlayers == null)
            return;

        if (playerInfoCache.TryGetValue(clientId, out PlayerData cachedData))
        {
            UpsertLobbyPlayer(cachedData);
            return;
        }

        PlayerData newData = new PlayerData
        {
            ClientId = clientId,
            PlayerName = "Player",
            PlayerColor = Color.white
        };

        playerInfoCache[clientId] = newData;
        UpsertLobbyPlayer(newData);
    }

    private IEnumerator SpawnPlayerDelayed(ulong clientId)
    {
        yield return null;
        yield return null;

        SpawnPlayerIfNeeded(clientId);
    }

    private void SpawnPlayerIfNeeded(ulong clientId)
    {
        if (!IsServer || NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
        {
            Debug.LogWarning($"ไม่พบ Client {clientId}");
            return;
        }

        if (client.PlayerObject != null)
        {
            ApplyCachedPlayerInfo(clientId);
            return;
        }

        if (SceneManager.GetActiveScene().name != "Lobby")
            return;

        if (tankPrefab == null)
        {
            Debug.LogError("SpawnPlayerIfNeeded: ยังไม่ได้ใส่ Tank Prefab!");
            return;
        }

        Transform spawnPoint = GetSpawnPoint(clientId);

        if (spawnPoint == null)
        {
            Debug.LogError($"ไม่สามารถหา Spawn Point ให้ Client {clientId}");
            return;
        }

        GameObject tankObject = Instantiate(tankPrefab, spawnPoint.position, spawnPoint.rotation);
        NetworkObject tank = tankObject.GetComponent<NetworkObject>();

        if (tank == null)
        {
            Debug.LogError("Tank ที่ Instantiate ไม่มี NetworkObject!");
            Destroy(tankObject);
            return;
        }

        MoveTankToSpawn(tank, spawnPoint.position, spawnPoint.rotation);

        tank.SpawnAsPlayerObject(clientId, true);

        RegisterPlayer(tank);
        ApplyCachedPlayerInfo(clientId);

        StartCoroutine(VerifyTankPosition(tank, clientId, spawnPoint.position, "LOBBY"));
    }

    private void ApplyCachedPlayerInfo(ulong clientId)
    {
        if (!IsServer || !playerInfoCache.TryGetValue(clientId, out PlayerData data) || NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            return;

        TankMovementNetwork tank = client.PlayerObject.GetComponent<TankMovementNetwork>();

        if (tank == null)
            return;

        string playerName = data.PlayerName.ToString().Trim();

        if (string.IsNullOrWhiteSpace(playerName))
            playerName = "Player";

        tank.SetPlayerInfo(playerName, data.PlayerColor);
    }

    // Spawn Position Verification
    private IEnumerator VerifyTankPosition(NetworkObject tank, ulong clientId, Vector3 expectedPosition, string location)
    {
        if (tank == null)
            yield break;

        yield return null;
        yield return null;
        yield return null;
        yield return new WaitForSeconds(0.5f);

        if (tank == null)
            yield break;

        float distance = Vector3.Distance(tank.transform.position, expectedPosition);

        if (distance <= 0.01f)
            yield break;

        Debug.LogWarning($"[{location}] Tank ของ Client {clientId} เคลื่อนจากตำแหน่งที่กำหนด\n" + $"Expected: {expectedPosition}\n" + $"Current: {tank.transform.position}");

        Rigidbody rb = tank.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.position = expectedPosition;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        tank.transform.position = expectedPosition;
        Physics.SyncTransforms();
    }

    private Transform GetSpawnPoint(ulong clientId)
    {
        if (SceneManager.GetActiveScene().name != "Lobby")
            return null;

        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        int playerIndex = GetPlayerIndex(clientId);
        int spawnIndex = playerIndex % spawnPoints.Length;

        return spawnPoints[spawnIndex];
    }

    private int GetPlayerIndex(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return 0;

        var clients = NetworkManager.Singleton.ConnectedClientsIds;

        for (int i = 0; i < clients.Count; i++)
        {
            if (clients[i] == clientId)
                return i;
        }

        return 0;
    }

    // ผู้เล่นลงทะเบียนก่อนเล่น
    private void RegisterPlayer(NetworkObject playerObject)
    {
        if (playerObject == null || !playerObject.IsSpawned)
            return;

        ulong clientId = playerObject.OwnerClientId;
        NetworkObjectReference playerReference = playerObject;

        if (!allPlayers.Contains(playerReference))
            allPlayers.Add(playerReference);

        TankMovementNetwork tankMovement = playerObject.GetComponent<TankMovementNetwork>();

        if (tankMovement == null)
        {
            Debug.LogWarning($"RegisterPlayer: Client {clientId} ไม่มี TankMovementNetwork");
            return;
        }

        if (playerInfoCache.TryGetValue(clientId, out PlayerData cachedData))
        {
            UpsertLobbyPlayer(cachedData);

            string cachedName = cachedData.PlayerName.ToString().Trim();

            if (string.IsNullOrWhiteSpace(cachedName))
                cachedName = "Player";

            tankMovement.SetPlayerInfo(cachedName, cachedData.PlayerColor);
            return;
        }

        for (int i = 0; i < LobbyPlayers.Count; i++)
        {
            PlayerData data = LobbyPlayers[i];

            if (data.ClientId != clientId)
                continue;

            string existingName = data.PlayerName.ToString().Trim();

            if (string.IsNullOrWhiteSpace(existingName))
                existingName = "Player";

            playerInfoCache[clientId] = new PlayerData
            {
                ClientId = clientId, PlayerName = existingName, PlayerColor = data.PlayerColor
            };

            tankMovement.SetPlayerInfo(existingName, data.PlayerColor);
            return;
        }

        PlayerData newPlayer = new PlayerData
        {
            ClientId = clientId,
            PlayerName = "Player",
            PlayerColor = Color.white
        };

        playerInfoCache[clientId] = newPlayer;
        UpsertLobbyPlayer(newPlayer);
        tankMovement.SetPlayerInfo("Player", Color.white);
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer)
            return;

        playerInfoCache.Remove(clientId);

        for (int i = allPlayers.Count - 1; i >= 0; i--)
        {
            if (allPlayers[i].TryGet(out NetworkObject playerObject, NetworkManager.Singleton) && playerObject.OwnerClientId == clientId)
            {
                allPlayers.RemoveAt(i);
            }
        }

        for (int i = LobbyPlayers.Count - 1; i >= 0; i--)
        {
            if (LobbyPlayers[i].ClientId == clientId)
                LobbyPlayers.RemoveAt(i);
        }
    }

    // อัปเดตข้อมูลผู้เล่น
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void UpdatePlayerLobbyInfoServerRpc(ulong clientId, string playerName, Color color)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (string.IsNullOrWhiteSpace(playerName))
            playerName = "Player";

        playerName = playerName.Trim();

        Debug.Log($"[COLOR DEBUG] ClientId={clientId} | Name={playerName} | Color={color}");

        PlayerData updatedData = new PlayerData
        {
            ClientId = clientId, PlayerName = playerName, PlayerColor = color
        };

        playerInfoCache[clientId] = updatedData;
        UpsertLobbyPlayer(updatedData);

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client) && client.PlayerObject != null)
        {
            TankMovementNetwork tank = client.PlayerObject.GetComponent<TankMovementNetwork>();

            if (tank != null)
                tank.SetPlayerInfo(playerName, color);
        }

        Debug.Log($"Player Info Updated | ClientId: {clientId} | Name: {playerName}");
    }

    // HP BOX
    private IEnumerator SpawnHPBoxRoutine()
    {
        while (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && SceneManager.GetActiveScene().name == "Lobby")
        {
            yield return new WaitForSeconds(spawnInterval);

            if (hpBoxPrefab == null)
                continue;

            if (hpBoxPrefab.GetComponent<NetworkObject>() == null)
            {
                Debug.LogError("HP Box Prefab ไม่มี NetworkObject!");
                continue;
            }

            Vector2 randomCircle = Random.insideUnitCircle * spawnRadius;
            Vector3 spawnPosition = new Vector3(randomCircle.x, 1f, randomCircle.y);

            GameObject hpBox = Instantiate(hpBoxPrefab, spawnPosition, Quaternion.identity);
            NetworkObject hpNetworkObject = hpBox.GetComponent<NetworkObject>();

            if (hpNetworkObject != null)
                hpNetworkObject.Spawn();
        }

        hpBoxCoroutine = null;
    }

    // Player RPCs
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void AddPlayerServerRpc(NetworkObjectReference playerRef)
    {
        if (!IsServer || NetworkManager.Singleton == null)
            return;

        if (!playerRef.TryGet(out NetworkObject playerObject, NetworkManager.Singleton))
            return;

        RegisterPlayer(playerObject);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SetPlayerServerRpc(NetworkObjectReference playerRef)
    {
        if (!IsServer || !allPlayers.Contains(playerRef) || NetworkManager.Singleton == null)
            return;

        if (!playerRef.TryGet(out NetworkObject playerObject, NetworkManager.Singleton))
            return;

        StartCoroutine(PlayerRespawnCoroutine(playerRef, NetworkManager.ServerTime.Time + 2.0));
    }

    private IEnumerator PlayerRespawnCoroutine(NetworkObjectReference playerRef, double delay)
    {
        while (NetworkManager.Singleton != null && NetworkManager.ServerTime.Time < delay)
            yield return null;

        if (NetworkManager.Singleton == null || !playerRef.TryGet(out NetworkObject playerObject, NetworkManager.Singleton))
            yield break;

        TankHealthNetwork playerHealth = playerObject.GetComponent<TankHealthNetwork>();

        if (playerHealth != null)
            playerHealth.RespawnTankServerRpc();
    }

    // Cleanup
    public override void OnNetworkDespawn()
    {
        if (hpBoxCoroutine != null)
        {
            StopCoroutine(hpBoxCoroutine);
            hpBoxCoroutine = null;
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        base.OnNetworkDespawn();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}