using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class Map2Manager : NetworkBehaviour
{
    private NetworkList<ulong> eliminatedPlayers;

    // ผู้เล่นที่มีสิทธิ์แข่ง Map2 เท่านั้น
    private HashSet<ulong> map2Players = new HashSet<ulong>();

    private bool winnerDeclared = false;
    private bool map2Started = false;

    private Coroutine winnerCheckCoroutine;

    [Header("Map2 Start")]
    [SerializeField] private float startDelay = 10f;
    [SerializeField] private TMP_Text countdownText;

    [Header("Winner UI")]
    [SerializeField] private GameObject winnerPanel;
    [SerializeField] private TMP_Text winnerText;

    private void Awake()
    {
        eliminatedPlayers = new NetworkList<ulong>();

        if (winnerPanel != null)
            winnerPanel.SetActive(false);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        Debug.Log("========== MAP2 MANAGER NETWORK SPAWN ==========\n" +
                  "IsServer: " + IsServer + "\n" +
                  "IsClient: " + IsClient + "\n" +
                  "IsHost: " + IsHost);

        if (IsServer)
        {
            SetupMap2Players();
            StartCoroutine(StartMap2());
        }
    }

    private void SetupMap2Players()
    {
        map2Players.Clear();

        HashSet<ulong> qualifiedPlayers = RaceManager.GetQualifiedPlayers();

        foreach (ulong clientId in qualifiedPlayers)
        {
            map2Players.Add(clientId);
        }

        Debug.Log("========================================");
        Debug.Log("MAP2 PLAYERS");

        foreach (ulong clientId in map2Players)
        {
            Debug.Log("Map2 Player: " + clientId + " | Name: " + GetPlayerNameByClientId(clientId));
        }

        Debug.Log("Total Map2 Players: " + map2Players.Count);
        Debug.Log("========================================");

        // เผื่อกรณีทดสอบ Map2 โดยตรง
        if (map2Players.Count == 0)
        {
            Debug.LogWarning("ไม่พบ Qualified Players จาก RaceManager");
            Debug.LogWarning("ใช้ Connected Clients เป็นผู้เล่น Map2 แทน");

            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("SetupMap2Players: NetworkManager เป็น NULL!");
                return;
            }

            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                map2Players.Add(clientId);
            }
        }

        Debug.Log("========== MAP2 PLAYER NAMES ==========");

        foreach (ulong clientId in map2Players)
        {
            Debug.Log("ClientId: " + clientId + " | PlayerName: " + GetPlayerNameByClientId(clientId));
        }

        Debug.Log("=======================================");
    }

    // เริ่มด่าน2
    private IEnumerator StartMap2()
    {
        yield return new WaitForSeconds(0.5f);

        Debug.Log("========================================");
        Debug.Log("MAP2 COUNTDOWN START");
        Debug.Log("========================================");

        SetAllPlayersMovement(false);
        FreezeAllPlayers(true);

        int countdown = Mathf.CeilToInt(startDelay);

        while (countdown > 0)
        {
            ShowCountdownClientRpc(countdown);
            Debug.Log("Map2 เริ่มใน " + countdown + " วินาที");

            yield return new WaitForSeconds(1f);
            countdown--;
        }

        ShowGoClientRpc();

        yield return new WaitForSeconds(1f);

        FreezeAllPlayers(false);
        SetAllPlayersMovement(true);

        yield return null;

        SetAllPlayersMovement(true);
        map2Started = true;

        Debug.Log("========================================");
        Debug.Log("MAP2 STARTED!");
        Debug.Log("TANKS UNFREEZED!");
        Debug.Log("MOVEMENT ENABLED!");
        Debug.Log("MAP2 ACTIVE PLAYERS = " + map2Players.Count);
        Debug.Log("========================================");

        CheckWinner();

        winnerCheckCoroutine = StartCoroutine(WinnerCheckLoop());
    }

    // เช็คการชนะด่าน
    private IEnumerator WinnerCheckLoop()
    {
        while (!winnerDeclared)
        {
            yield return new WaitForSeconds(0.2f);
            CheckWinner();
        }
    }

    // FREEZE / UNFREEZE อยู่กับที่ข้างบบอากาศ
    private void FreezeAllPlayers(bool freeze)
    {
        if (!IsServer)
            return;

        if (NetworkManager.Singleton == null)
            return;

        foreach (ulong clientId in map2Players)
        {
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
                continue;

            if (client.PlayerObject == null)
                continue;

            Rigidbody rb = client.PlayerObject.GetComponent<Rigidbody>();

            if (rb == null)
                continue;

            if (freeze)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.useGravity = false;
                rb.isKinematic = true;
                rb.Sleep();
            }
            else
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.WakeUp();
            }

            Debug.Log("Map2: " + (freeze ? "FREEZE" : "UNFREEZE") + " Player " + clientId);
        }

        FreezePlayersClientRpc(freeze);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void FreezePlayersClientRpc(bool freeze)
    {
        if (NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (!map2Players.Contains(localClientId))
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(localClientId, out NetworkClient client))
            return;

        if (client.PlayerObject == null)
            return;

        Rigidbody rb = client.PlayerObject.GetComponent<Rigidbody>();

        if (rb == null)
            return;

        if (freeze)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.Sleep();
        }
        else
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }
    }

    // กลับมาขยับได้
    private void SetAllPlayersMovement(bool canMove)
    {
        if (!IsServer)
            return;

        SetPlayersMovementClientRpc(canMove);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void SetPlayersMovementClientRpc(bool canMove)
    {
        if (NetworkManager.Singleton == null)
            return;

        ulong localClientId = NetworkManager.Singleton.LocalClientId;

        if (!map2Players.Contains(localClientId))
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(localClientId, out NetworkClient client))
            return;

        if (client.PlayerObject == null)
            return;

        TankMovementNetwork tank = client.PlayerObject.GetComponent<TankMovementNetwork>();

        if (tank != null)
        {
            tank.SetCanMove(canMove);
            Debug.Log("Map2 Movement | Player " + localClientId + " | CanMove = " + canMove);
        }

        TankShootingNetwork shooting = client.PlayerObject.GetComponent<TankShootingNetwork>();

        if (shooting != null)
            shooting.enabled = canMove;
    }

    // UI นับเวลาถอยหลัง
    [Rpc(SendTo.ClientsAndHost)]
    private void ShowCountdownClientRpc(int number)
    {
        if (countdownText != null)
            countdownText.text = number.ToString();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowGoClientRpc()
    {
        if (countdownText != null)
        {
            countdownText.text = "GO!";
            StartCoroutine(ClearCountdown());
        }
    }

    private IEnumerator ClearCountdown()
    {
        yield return new WaitForSeconds(1f);

        if (countdownText != null)
            countdownText.text = "";
    }

    public bool IsPlayerEliminated(ulong clientId)
    {
        if (eliminatedPlayers == null)
            return false;

        return eliminatedPlayers.Contains(clientId);
    }

    public bool IsPlayerAlive(ulong clientId)
    {
        if (!map2Players.Contains(clientId))
            return false;

        return !IsPlayerEliminated(clientId);
    }

    public void EliminatePlayer(ulong clientId)
    {
        if (!IsServer)
            return;

        if (!map2Players.Contains(clientId))
        {
            Debug.Log("Player " + clientId + " ไม่ได้แข่ง Map2");
            return;
        }

        if (eliminatedPlayers.Contains(clientId))
            return;

        eliminatedPlayers.Add(clientId);

        Debug.Log("========================================\n" +
                  "PLAYER ELIMINATED\n" +
                  "Client ID: " + clientId + "\n" +
                  "Player Name: " + GetPlayerNameByClientId(clientId) + "\n" +
                  "========================================");

        SetPlayerDeadClientRpc(clientId);
        CheckWinner();
    }

    // ชื่อผู้เล่น
    private string GetPlayerNameByClientId(ulong clientId)
    {
        // ใช้ GameManagerNetwork เป็นแหล่งข้อมูลหลัก
        GameManagerNetwork gameManager = GameManagerNetwork.Instance;

        if (gameManager != null)
        {
            string playerName = gameManager.GetPlayerName(clientId);

            if (!string.IsNullOrWhiteSpace(playerName) && playerName != "Player")
            {
                Debug.Log("Map2Manager: ดึงชื่อสำเร็จ | " +
                          "ClientId: " + clientId +
                          " | Name: " + playerName);

                return playerName;
            }

            Debug.LogWarning("Map2Manager: GetPlayerName ส่งชื่อว่างหรือชื่อสำรอง | " +
                             "ClientId: " + clientId);
        }
        else
        {
            Debug.LogWarning("Map2Manager: ไม่พบ GameManagerNetwork.Instance");
        }

        // ลองอ่าน Cache โดยตรงอีกครั้ง
        string cachedName = GameManagerNetwork.GetCachedPlayerName(clientId);

        if (!string.IsNullOrWhiteSpace(cachedName))
        {
            Debug.Log("Map2Manager: ดึงชื่อจาก Cache สำเร็จ | " +
                      "ClientId: " + clientId +
                      " | Name: " + cachedName);

            return cachedName;
        }

        Debug.LogWarning("Map2Manager: ไม่พบชื่อจริงของ ClientId " + clientId +
                         " | ใช้ชื่อสำรอง Player " + clientId);

        return "Player " + clientId;
    }

    // ชนะด่าน
    private void CheckWinner()
    {
        if (!IsServer || winnerDeclared || !map2Started)
            return;

        if (NetworkManager.Singleton == null)
            return;

        int alivePlayers = 0;
        ulong winnerClientId = 0;

        foreach (ulong clientId in map2Players)
        {
            if (eliminatedPlayers.Contains(clientId))
                continue;

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
                continue;

            if (client.PlayerObject == null)
                continue;

            alivePlayers++;
            winnerClientId = clientId;
        }

        Debug.Log("========================================\n" +
                  "MAP2 WINNER CHECK\n" +
                  "MAP2 PLAYERS: " + map2Players.Count + "\n" +
                  "ELIMINATED: " + eliminatedPlayers.Count + "\n" +
                  "ALIVE PLAYERS: " + alivePlayers + "\n" +
                  "========================================");

        if (alivePlayers > 1)
            return;

        if (alivePlayers <= 0)
        {
            Debug.LogWarning("Map2: ไม่มีผู้เล่นเหลืออยู่!");
            return;
        }

        winnerDeclared = true;

        string winnerName = GetPlayerNameByClientId(winnerClientId);

        Debug.Log("========================================\n" +
                  "WINNER: " + winnerName + "\n" +
                  "CLIENT ID: " + winnerClientId + "\n" +
                  "========================================");

        ShowWinnerClientRpc(winnerClientId, winnerName);

        if (winnerCheckCoroutine != null)
        {
            StopCoroutine(winnerCheckCoroutine);
            winnerCheckCoroutine = null;
        }
    }

    // ผู้เล่นที่ตายหรือแพ้
    [Rpc(SendTo.ClientsAndHost)]
    private void SetPlayerDeadClientRpc(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
            return;

        if (client.PlayerObject == null)
            return;

        TankMovementNetwork tank = client.PlayerObject.GetComponent<TankMovementNetwork>();

        if (tank != null)
            tank.SetCanMove(false);

        TankShootingNetwork shooting = client.PlayerObject.GetComponent<TankShootingNetwork>();

        if (shooting != null)
            shooting.enabled = false;

        Rigidbody rb = client.PlayerObject.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (NetworkManager.Singleton.LocalClientId == clientId)
        {
            Spectator spectator = client.PlayerObject.GetComponent<Spectator>();

            if (spectator != null)
            {
                spectator.StartSpectator();
            }
            else
            {
                Debug.LogError("Map2Manager: Player " + clientId + " ไม่มี Spectator component!");
            }
        }

        Debug.Log("Player " + clientId + " ถูกกำจัดออกจากรอบนี้");
    }

    // UI ของผู้ชนะ
    [Rpc(SendTo.ClientsAndHost)]
    private void ShowWinnerClientRpc(ulong winnerClientId, string winnerName)
    {
        if (string.IsNullOrWhiteSpace(winnerName))
            winnerName = "Player " + winnerClientId;

        if (winnerPanel != null)
            winnerPanel.SetActive(true);
        else
            Debug.LogWarning("Map2Manager: ยังไม่ได้กำหนด Winner Panel ใน Inspector");

        if (winnerText != null)
            winnerText.text = "WINNER!\n" + winnerName;
        else
            Debug.LogWarning("Map2Manager: ยังไม่ได้กำหนด Winner Text ใน Inspector");

        Debug.Log("ผู้ชนะคือ " + winnerName + " (Client ID: " + winnerClientId + ")");
    }

    // Network Despawn
    public override void OnNetworkDespawn()
    {
        if (winnerCheckCoroutine != null)
        {
            StopCoroutine(winnerCheckCoroutine);
            winnerCheckCoroutine = null;
        }

        if (eliminatedPlayers != null)
            eliminatedPlayers.Dispose();

        base.OnNetworkDespawn();
    }
}