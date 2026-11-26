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

public class RelayRoomManager : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_InputField joinCodeInput;
    [SerializeField] private TMP_Text joinCodeText;
    [SerializeField] private TMP_Text statusText;

    [Header("Room Settings")]
    [Tooltip("จำนวน Client ที่เข้าร่วมได้ ไม่รวม Host")]
    [SerializeField, Min(1)] private int maxConnections = 3;

    private bool servicesReady;
    private bool busy;

    private const string ConnectionType = "wss";

    private void Start()
    {
        if (joinCodeText != null)
            joinCodeText.text = "";

        SetStatus("พร้อมสร้างห้องหรือเข้าร่วมห้อง");
    }

    // เรียกจากปุ่ม Create Room
    public async void CreateRoom()
    {
        if (busy || !CanStartNetwork())
            return;

        busy = true;
        SetStatus("กำลังสร้างห้อง...");

        try
        {
            await InitializeServicesAsync();

            Allocation allocation =
                await RelayService.Instance.CreateAllocationAsync(maxConnections);

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            UnityTransport transport = GetTransport();

            transport.SetRelayServerData(
                AllocationUtils.ToRelayServerData(allocation, ConnectionType));

            transport.UseWebSockets = true;

            bool started = NetworkManager.Singleton.StartHost();

            if (!started)
            {
                SetStatus("เริ่ม Host ไม่สำเร็จ");
                return;
            }

            if (joinCodeText != null)
                joinCodeText.text = joinCode;

            SetStatus("สร้างห้องสำเร็จ! ส่งรหัสให้เพื่อน");
            Debug.Log($"[Relay] Room Join Code: {joinCode}");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SetStatus("สร้างห้องไม่สำเร็จ: " + ex.Message);
        }
        finally
        {
            busy = false;
        }
    }

    // เรียกจากปุ่ม Join Room
    public async void JoinRoom()
    {
        if (busy || !CanStartNetwork())
            return;

        string code = joinCodeInput != null ? joinCodeInput.text.Trim().ToUpperInvariant() : "";

        if (string.IsNullOrWhiteSpace(code))
        {
            SetStatus("กรุณากรอกรหัสห้อง");
            return;
        }

        busy = true;
        SetStatus("กำลังเข้าร่วมห้อง...");

        try
        {
            await InitializeServicesAsync();

            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);

            UnityTransport transport = GetTransport();

            transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));

            transport.UseWebSockets = true;

            bool started = NetworkManager.Singleton.StartClient();

            if (!started)
            {
                SetStatus("เริ่ม Client ไม่สำเร็จ");
                return;
            }

            SetStatus("กำลังเชื่อมต่อกับ Host...");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            SetStatus("เข้าห้องไม่สำเร็จ: " + ex.Message);
        }
        finally
        {
            busy = false;
        }
    }

    private bool CanStartNetwork()
    {
        if (NetworkManager.Singleton == null)
        {
            SetStatus("ไม่พบ NetworkManager");
            return false;
        }

        if (NetworkManager.Singleton.IsListening)
        {
            SetStatus("คุณเชื่อมต่ออยู่แล้ว");
            return false;
        }

        return true;
    }

    private async Task InitializeServicesAsync()
    {
        if (!servicesReady)
        {
            await UnityServices.InitializeAsync();
            servicesReady = true;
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
            throw new InvalidOperationException("ไม่พบ UnityTransport บน NetworkManager");
        }

        return transport;
    }

    private void SetStatus(string message)
    {
        Debug.Log("[RelayRoom] " + message);

        if (statusText != null)
            statusText.text = message;
    }
}