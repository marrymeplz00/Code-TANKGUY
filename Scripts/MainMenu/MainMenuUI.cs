using System;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuUI : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string lobbySceneName = "Lobby";

    [Header("Player Name")]
    [SerializeField] private TMP_InputField nameInputField;

    [Header("Join Room")]
    [SerializeField] private TMP_InputField joinCodeInputField;

    [Header("Room Settings")]
    [Tooltip("จำนวนผู้เล่นที่เข้าร่วมได้ ไม่รวม Host")]
    [SerializeField, Min(1)] private int maxConnections = 3;

    // เก็บรหัสไว้ข้าม Scene ภายในเกมของผู้เล่นแต่ละคน
    public static string CurrentRoomCode { get; private set; } = "";

    private bool busy;

    private const string ConnectionType = "wss";

    public async void CreateLobby()
    {
        if (busy)
            return;

        if (!SavePlayerName())
            return;

        if (!CanStartNetwork())
            return;

        busy = true;

        try
        {
            await InitializeServicesAsync();

            Debug.Log("[Relay] กำลังสร้างห้อง...");

            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            UnityTransport transport = GetTransport();

            // ตั้ง Relay และ WebSocket ก่อนเริ่ม Host
            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));

            transport.UseWebSockets = true;

            bool started = NetworkManager.Singleton.StartHost();

            if (!started)
            {
                CurrentRoomCode = "";
                Debug.LogError("ไม่สามารถ Start Host ได้!");
                return;
            }

            CurrentRoomCode = joinCode;

            Debug.Log(
                $"[Relay] สร้างห้องสำเร็จ | Join Code: {joinCode}"
            );

            // ให้ Host สั่งเปลี่ยน Scene ผ่าน Netcode
            if (NetworkManager.Singleton.SceneManager == null)
            {
                Debug.LogError("ไม่พบ NetworkSceneManager " + "กรุณาเปิด Enable Scene Management");
                return;
            }

            NetworkManager.Singleton.SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
        }
        catch (Exception ex)
        {
            Debug.LogError("[Relay] สร้างห้องไม่สำเร็จ: " + ex);
        }
        finally
        {
            busy = false;
        }
    }

    public async void JoinLobby()
    {
        if (busy)
            return;

        if (!SavePlayerName())
            return;

        if (!CanStartNetwork())
            return;

        string joinCode = joinCodeInputField != null ? joinCodeInputField.text.Trim().ToUpperInvariant() : "";

        if (string.IsNullOrWhiteSpace(joinCode))
        {
            Debug.LogWarning("กรุณากรอกรหัสห้อง!");
            return;
        }

        busy = true;

        try
        {
            await InitializeServicesAsync();

            Debug.Log("[Relay] กำลังเข้าร่วมห้อง: " + joinCode);

            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

            UnityTransport transport = GetTransport();

            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));

            transport.UseWebSockets = true;

            bool started = NetworkManager.Singleton.StartClient();

            if (!started)
            {
                Debug.LogError("ไม่สามารถ Start Client ได้!");
                return;
            }

            // เก็บรหัสที่ใช้เข้าห้อง เพื่อแสดงในฉาก Lobby
            CurrentRoomCode = joinCode;

            Debug.Log("[Relay] เริ่ม Client แล้ว กำลังรอเชื่อมต่อกับ Host...");
            // ไม่ LoadScene เอง
            // Host จะเป็นผู้ส่ง Client ไปยัง Lobby
        }
        catch (Exception ex)
        {
            Debug.LogError("[Relay] เข้าร่วมห้องไม่สำเร็จ: " + ex);
        }
        finally
        {
            busy = false;
        }
    }

    private bool SavePlayerName()
    {
        string playerName = nameInputField != null ? nameInputField.text.Trim() : "";

        if (string.IsNullOrWhiteSpace(playerName))
        {
            Debug.LogWarning("กรุณาตั้งชื่อก่อนเข้าเล่น!");
            return false;
        }

        PlayerPrefs.SetString("PlayerName", playerName);
        PlayerPrefs.Save();

        return true;
    }

    private bool CanStartNetwork()
    {
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("ไม่พบ NetworkManager!");
            return false;
        }

        if (NetworkManager.Singleton.IsListening)
        {
            Debug.LogWarning("NetworkManager กำลังทำงานอยู่แล้ว");
            return false;
        }

        return true;
    }

    private async Task InitializeServicesAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            await UnityServices.InitializeAsync();
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    private UnityTransport GetTransport()
    {
        UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();

        if (transport == null)
        {
            throw new InvalidOperationException("ไม่พบ UnityTransport บน NetworkManager!");
        }

        return transport;
    }

    public void QuitGame()
    {
        Debug.Log("กำลังออกจากเกม...");

    #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
    #else
        Application.Quit();
    #endif
    }
}