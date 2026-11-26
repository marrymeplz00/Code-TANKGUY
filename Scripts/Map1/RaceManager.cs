using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RaceManager : NetworkBehaviour
{
    [Header("Spawn")]
    [SerializeField] private Transform[] spawnPoints;

    [Header("Race")]
    [SerializeField] private float countdownTime = 15f;
    [SerializeField] private float finishPercent = 0.7f;

    [Header("Next Round")]
    [SerializeField] private float endDelay = 5f;
    [SerializeField] private string nextSceneName = "Map2";

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI countdownText;

    private NetworkVariable<bool> raceStarted = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<int> finishedPlayers = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private NetworkVariable<int> requiredPlayers = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly HashSet<ulong> finishedClientIds = new();

    
    // ยืนยันผู้เล่นที่ผ่านด่านแรก
    // เก็บ ClientId ของคนที่ผ่านด่านแรก

    private static readonly HashSet<ulong> qualifiedClientIds = new();
    private bool loadingNextScene = false;
    public bool RaceStarted => raceStarted.Value;

    // Check Qualified
    public static bool IsPlayerQualified(ulong clientId)
    {
        return qualifiedClientIds.Contains(clientId);
    }

    // GET Qualified Players
    public static HashSet<ulong> GetQualifiedPlayers()
    {
        return new HashSet<ulong>(qualifiedClientIds);
    }

    // Get Spawn Point
    public Transform[] GetSpawnPoints()
    {
        return spawnPoints;
    }

    private void Start()
    {
        if (countdownText != null)
        {
            countdownText.text = "";
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        raceStarted.OnValueChanged += OnRaceStartedChanged;

        if (IsServer)
        {
            StartCoroutine(StartRace());
        }
    }

    // เริ่มเกม
    private IEnumerator StartRace()
    {
        yield return new WaitForSeconds(1f);

        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("RaceManager: ไม่พบ NetworkManager!");

            yield break;
        }

        finishedClientIds.Clear();

        // ล้างรายชื่อผู้ผ่านจากรอบก่อน
        qualifiedClientIds.Clear();

        finishedPlayers.Value = 0;
        raceStarted.Value = false;
        loadingNextScene = false;


        // นับจำนวนผู้เล่น
        int totalPlayers = NetworkManager.Singleton.ConnectedClientsIds.Count;

        // คำนวณ 70% ของผู้เล่นทั้งหมด เพราะด่านนี้จะเอาผู้เล่นผ่านแค่70% จากผู้เล่นทั้งหมด
        requiredPlayers.Value = Mathf.Max(1, Mathf.CeilToInt( totalPlayers * finishPercent));


        Debug.Log(
            "========================================\n" +
            "RACE SETUP\n" +
            "Total Players : " + totalPlayers + "\n" +
            "Finish Percent: " + (finishPercent * 100f) + "%\n" +
            "Required      : " + requiredPlayers.Value + "\n" +
            "========================================"
        );

        // เช็คตรงจุดSpawn Point
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("RaceManager: ไม่มี Spawn Points!");
        }
        else
        {
            Debug.Log( "RaceManager: Spawn Points = " + spawnPoints.Length);

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] == null)
                {
                    Debug.LogError("Race Spawn Point " + i + " เป็น NULL!");
                }
                else
                {
                    Debug.Log("Race Spawn Point " + i + ": " + spawnPoints[i].name + " | Position = " + spawnPoints[i].position);
                }
            }
        }

        // นับเวลาถยหลัง
        for (
            int i = Mathf.CeilToInt(countdownTime);
            i > 0;
            i--
        )
        {
            ShowCountdownClientRpc(i);

            yield return new WaitForSeconds(1f);
        }

        // เริ่มเล่น
        ShowGoClientRpc();

        raceStarted.Value = true;

        Debug.Log(
            "========================================\n" +
            "RACE STARTED!\n" +
            "Players: " + totalPlayers + "\n" +
            "Need to finish: " + requiredPlayers.Value + "\n" +
            "========================================"
        );
    }

    private void OnRaceStartedChanged(
        bool oldValue,
        bool newValue)
    {
        if (newValue)
        {
            Debug.Log("Race Started!");
        }
    }

    // UI ตัวนับเวลาถอยหลัง

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowCountdownClientRpc(int number)
    {
        if (countdownText != null)
        {
            countdownText.text = number.ToString();
        }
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
        {
            countdownText.text = "";
        }
    }

    public void PlayerReachedFinish(ulong clientId)
    {
        if (!IsServer)
            return;

        if (!raceStarted.Value)
        {
            Debug.Log("Player " + clientId + " ถึงเส้นชัย แต่ Race ยังไม่เริ่ม");

            return;
        }

        if (finishedClientIds.Contains(clientId))
        {
            Debug.Log("Player " + clientId + " ถึงเส้นชัยไปแล้ว ไม่นับซ้ำ");

            return;
        }

        // เพิ่มผู้เล่นที่แข่งเสร็จ

        finishedClientIds.Add(clientId);

        finishedPlayers.Value++;


        int remaining = Mathf.Max(0, requiredPlayers.Value - finishedPlayers.Value);


        Debug.Log(
            "========================================\n" +
            "PLAYER " + clientId + " FINISHED!\n" +
            "Finished: " + finishedPlayers.Value + "\n" +
            "Required: " + requiredPlayers.Value + "\n" +
            "Remaining: " + remaining + "\n" +
            "========================================"
        );


        CheckRaceFinished();
    }

    // ตรวจว่าการแข่งเสร็จสิ้นแล้ว
    private void CheckRaceFinished()
    {
        if (!IsServer)
            return;

        if (loadingNextScene)
            return;

        if (finishedPlayers.Value <
            requiredPlayers.Value)
        {
            return;
        }

        // เซฟผู้เล่นที่ผ่านด่านแรก
        qualifiedClientIds.Clear();

        foreach (ulong clientId in finishedClientIds)
        {
            qualifiedClientIds.Add(clientId);
        }


        Debug.Log(
            "========================================\n" +
            "QUALIFIED PLAYERS FOR MAP2\n" +
            "Total Qualified: " +
            qualifiedClientIds.Count +
            "\n" +
            "========================================"
        );

        foreach (ulong clientId in qualifiedClientIds)
        {
            Debug.Log(
                "Qualified Client ID: " +
                clientId
            );
        }

        // จบการแข่ง
        raceStarted.Value = false;
        loadingNextScene = true;


        Debug.Log(
            "========================================\n" +
            "RACE FINISHED!\n" +
            "Players finished: " +
            finishedPlayers.Value + "\n" +
            "Players required: " +
            requiredPlayers.Value + "\n" +
            "Qualified for Map2: " +
            qualifiedClientIds.Count + "\n" +
            "Next Scene: " +
            nextSceneName + "\n" +
            "========================================"
        );


        StartCoroutine(
            EndRaceAndLoadNextScene()
        );
    }

        // จบการแข่งและรอโหลดด่านต่อไป 
    private IEnumerator EndRaceAndLoadNextScene()
    {
    
        ShowEndClientRpc();

        Debug.Log("Race จบแล้ว กำลังรอ " + endDelay + " วินาที...");

        yield return new WaitForSeconds(endDelay);

        if (!IsServer)
            yield break;

        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("ไม่สามารถโหลด Map2 ได้ " + "เพราะ NetworkManager เป็น NULL!");

            yield break;
        }


        Debug.Log("กำลังโหลด Scene: " + nextSceneName);

        NetworkManager.Singleton.SceneManager.LoadScene(nextSceneName, LoadSceneMode.Single);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowEndClientRpc()
    {
        if (countdownText != null)
        {
            countdownText.text = "END";
        }
    }

    public override void OnNetworkDespawn()
    {
        raceStarted.OnValueChanged -= OnRaceStartedChanged;
        base.OnNetworkDespawn();
    }
}