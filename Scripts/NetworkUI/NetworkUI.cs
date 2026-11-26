using System.Collections;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class NetworkUI : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField] private Button hostButton;
    [SerializeField] private Button clientButton;

    [Header("Lobby UI")]
    [SerializeField] private TMP_InputField nameInputField;
    [SerializeField] private Button colorButton;
    [SerializeField] private Color[] playerColors;

    [Header("Lobby List")]
    [SerializeField] private TextMeshProUGUI lobbyListText;

    [Header("Room Code UI")]
    [SerializeField] private TextMeshProUGUI roomCodeText;
    [SerializeField] private Button copyRoomCodeButton;

    private int currentColorIndex;
    private string playerName = "Player";

    private Coroutine waitForGameManagerCoroutine;

    public string GetPlayerName()
    {
        return playerName;
    }

    public Color GetPlayerColor()
    {
        if (playerColors == null || playerColors.Length == 0)
            return Color.white;

        currentColorIndex = Mathf.Clamp(currentColorIndex, 0, playerColors.Length - 1);

        Color color = playerColors[currentColorIndex];

        // บังคับ Alpha ให้ทึบแสง
        color.a = 1f;

        return color;
    }

    private void Awake()
    {
        if (hostButton != null)
            hostButton.onClick.AddListener(StartHost);

        if (clientButton != null)
            clientButton.onClick.AddListener(StartClient);

        if (colorButton != null)
            colorButton.onClick.AddListener(ChangeColor);

        if (nameInputField != null)
            nameInputField.onValueChanged.AddListener(OnNameChanged);

        if (copyRoomCodeButton != null)
            copyRoomCodeButton.onClick.AddListener(CopyRoomCode);
    }

    private void Start()
    {
        LoadPlayerInfo();

        // แสดงรหัสห้องในฉาก Lobby
        UpdateRoomCodeUI();

        if (lobbyListText != null)
        {
            lobbyListText.gameObject.SetActive(true);
            lobbyListText.enabled = true;
            lobbyListText.color = Color.white;
            lobbyListText.richText = true;
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnSceneLoadCompleted;
            }
        }

        UpdateColorButton();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient)
        {
            StartWaitForGameManager();
        }
    }

    // HOST / CLIENT
    public void StartHost()
    {
        SavePlayerInfo();

        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("ไม่พบ NetworkManager ใน Scene!");
            return;
        }

        if (NetworkManager.Singleton.IsListening)
        {
            Debug.LogWarning("NetworkManager กำลังทำงานอยู่แล้ว ไม่ต้องเชื่อมต่อซ้ำ");
            return;
        }

        // ใช้สำหรับการเชื่อมต่อแบบปกติเท่านั้น
        // ถ้าสร้างห้องผ่าน MainMenuUI จะเชื่อมต่อ Relay มาแล้ว
        bool started = NetworkManager.Singleton.StartHost();

        if (started)
        {
            Debug.Log("Host Started");
        }
        else
        {
            Debug.LogError("ไม่สามารถ Start Host ได้");
        }
    }

    public void StartClient()
    {
        SavePlayerInfo();

        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("ไม่พบ NetworkManager ใน Scene!");
            return;
        }

        if (NetworkManager.Singleton.IsListening)
        {
            Debug.LogWarning("NetworkManager กำลังทำงานอยู่แล้ว ไม่ต้องเชื่อมต่อซ้ำ");
            return;
        }

        // ใช้สำหรับการเชื่อมต่อแบบปกติเท่านั้น
        // ถ้าเข้าห้องผ่าน MainMenuUI จะตั้งค่า Relay มาก่อนแล้ว
        bool started = NetworkManager.Singleton.StartClient();

        if (started)
        {
            Debug.Log("Client Started");
        }
        else
        {
            Debug.LogError("ไม่สามารถ Start Client ได้");
        }
    }

    // ข้อมูลผู้เล่น
    private void SavePlayerInfo()
    {
        string inputName = nameInputField != null ? nameInputField.text.Trim() : string.Empty;

        if (string.IsNullOrEmpty(inputName))
        {
            inputName = PlayerPrefs.GetString("PlayerName", "Player");
        }

        playerName = inputName;

        PlayerPrefs.SetString("PlayerName", playerName);
        PlayerPrefs.SetInt("PlayerColorIndex", currentColorIndex);
        PlayerPrefs.Save();

        Debug.Log("Player Name Saved: " + playerName);
    }

    private void LoadPlayerInfo()
    {
        playerName = PlayerPrefs.GetString("PlayerName", "Player");
        currentColorIndex = PlayerPrefs.GetInt("PlayerColorIndex", 0);

        if (playerColors != null && playerColors.Length > 0)
        {
            currentColorIndex = Mathf.Clamp(currentColorIndex, 0, playerColors.Length - 1);
        }

        if (nameInputField != null)
        {
            nameInputField.SetTextWithoutNotify(playerName);
        }

        Debug.Log("Player Name Loaded: " + playerName);
    }

    private void OnNameChanged(string newName)
    {
        playerName = string.IsNullOrWhiteSpace(newName) ? "Player" : newName.Trim();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient && IsLobbyScene())
        {
            if (GameManagerNetwork.Instance != null && GameManagerNetwork.Instance.IsSpawned)
            {
                SendPlayerInfoToServer();
            }
        }
    }

    // สี
    private void ChangeColor()
    {
        if (playerColors == null || playerColors.Length == 0)
            return;

        currentColorIndex = (currentColorIndex + 1) % playerColors.Length;

        PlayerPrefs.SetInt("PlayerColorIndex", currentColorIndex);
        PlayerPrefs.Save();

        UpdateColorButton();

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient && IsLobbyScene())
        {
            if (GameManagerNetwork.Instance != null && GameManagerNetwork.Instance.IsSpawned)
            {
                SendPlayerInfoToServer();
            }
        }
    }

    private void UpdateColorButton()
    {
        if (colorButton == null)
            return;

        if (playerColors == null || playerColors.Length == 0)
            return;

        Image image = colorButton.GetComponent<Image>();

        if (image != null)
        {
            image.color = GetPlayerColor();
        }
    }

    // โค้ดของห้อง
    private void UpdateRoomCodeUI()
    {
        if (roomCodeText == null)
            return;

        string code = MainMenuUI.CurrentRoomCode;

        if (string.IsNullOrWhiteSpace(code))
        {
            roomCodeText.text = "Room Code: ---";
        }
        else
        {
            roomCodeText.text = "Room Code: " + code;
        }
    }

    public void CopyRoomCode()
    {
        string code = MainMenuUI.CurrentRoomCode;

        if (string.IsNullOrWhiteSpace(code))
        {
            Debug.LogWarning("ยังไม่มีรหัสห้องให้คัดลอก");
            return;
        }

        GUIUtility.systemCopyBuffer = code;

        Debug.Log("คัดลอกรหัสห้องแล้ว: " + code);

        // แสดงข้อความยืนยันบน UI ถ้ามีช่องข้อความ
        if (roomCodeText != null)
        {
            roomCodeText.text = "Room Code: " + code + " (Copied!)";
        }
    }

    // การเชื่อมต่อ
    private void OnClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (clientId != NetworkManager.Singleton.LocalClientId)
            return;

        Debug.Log("Connected! ClientId = " + clientId);

        if (lobbyListText != null)
        {
            lobbyListText.gameObject.SetActive(true);
            lobbyListText.enabled = true;
        }

        UpdateRoomCodeUI();
        StartWaitForGameManager();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null)
            return;

        if (clientId != NetworkManager.Singleton.LocalClientId)
            return;

        Debug.Log("Disconnected");

        if (waitForGameManagerCoroutine != null)
        {
            StopCoroutine(waitForGameManagerCoroutine);
            waitForGameManagerCoroutine = null;
        }

        UnsubscribeLobbyList();

        if (lobbyListText != null)
        {
            lobbyListText.text = string.Empty;
        }
    }

    // เปลี่ยนซีน
    private void OnSceneLoadCompleted(string sceneName, LoadSceneMode loadSceneMode, System.Collections.Generic.List<ulong> clientsCompleted, System.Collections.Generic.List<ulong> clientsTimedOut)
    {
        Debug.Log("Scene Loaded: " + sceneName);

        if (sceneName == "Lobby")
        {
            UpdateRoomCodeUI();

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient)
            {
                if (lobbyListText != null)
                {
                    lobbyListText.gameObject.SetActive(true);
                    lobbyListText.enabled = true;
                }

                StartWaitForGameManager();
            }
        }
    }

    private bool IsLobbyScene()
    {
        return SceneManager.GetActiveScene().name == "Lobby";
    }

    private void StartWaitForGameManager()
    {
        if (waitForGameManagerCoroutine != null)
        {
            StopCoroutine(waitForGameManagerCoroutine);
        }

        waitForGameManagerCoroutine = StartCoroutine(WaitForGameManager());
    }

    private IEnumerator WaitForGameManager()
    {
        float timer = 0f;
        const float timeout = 10f;

        while (GameManagerNetwork.Instance == null)
        {
            timer += Time.deltaTime;

            if (timer >= timeout)
            {
                Debug.LogError("ไม่พบ GameManagerNetwork หลังจากรอ 10 วินาที!");

                waitForGameManagerCoroutine = null;
                yield break;
            }

            yield return null;
        }

        timer = 0f;

        while (!GameManagerNetwork.Instance.IsSpawned)
        {
            timer += Time.deltaTime;

            if (timer >= timeout)
            {
                Debug.LogError("GameManagerNetwork ยังไม่ Network Spawn หลังจากรอ 10 วินาที!");

                waitForGameManagerCoroutine = null;
                yield break;
            }

            yield return null;
        }

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsClient)
        {
            Debug.LogWarning("NetworkManager ยังไม่เป็น Client");

            waitForGameManagerCoroutine = null;
            yield break;
        }

        playerName = PlayerPrefs.GetString("PlayerName", "Player");
        currentColorIndex = PlayerPrefs.GetInt("PlayerColorIndex", 0);

        if (playerColors != null && playerColors.Length > 0)
        {
            currentColorIndex = Mathf.Clamp(currentColorIndex, 0, playerColors.Length - 1);
        }

        SubscribeLobbyList();

        if (IsLobbyScene())
        {
            SendPlayerInfoToServer();
        }

        waitForGameManagerCoroutine = null;
    }

    // หาข้อมูลผู้เล่น
    private void SendPlayerInfoToServer()
    {
        if (GameManagerNetwork.Instance == null || !GameManagerNetwork.Instance.IsSpawned)
        {
            Debug.LogWarning("GameManagerNetwork ยังไม่พร้อมส่งข้อมูล");
            return;
        }

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsClient || !IsLobbyScene())
        {
            return;
        }

        ulong clientId = NetworkManager.Singleton.LocalClientId;

        Debug.Log($"ส่ง Player Info: ClientId={clientId}, " + $"Name={playerName}, Color={GetPlayerColor()}");

        GameManagerNetwork.Instance.UpdatePlayerLobbyInfoServerRpc(clientId, playerName, GetPlayerColor());
    }

    // ล็อบบี้
    private void SubscribeLobbyList()
    {
        if (GameManagerNetwork.Instance == null || GameManagerNetwork.Instance.LobbyPlayers == null)
        {
            Debug.LogWarning("LobbyPlayers ยังไม่พร้อม");
            return;
        }

        GameManagerNetwork.Instance.LobbyPlayers.OnListChanged -= UpdateLobbyUI;
        GameManagerNetwork.Instance.LobbyPlayers.OnListChanged += UpdateLobbyUI;

        Debug.Log("Subscribe Lobby List สำเร็จ");

        RefreshLobbyUI();
    }

    private void UnsubscribeLobbyList()
    {
        if (GameManagerNetwork.Instance == null || GameManagerNetwork.Instance.LobbyPlayers == null)
        {
            return;
        }

        GameManagerNetwork.Instance.LobbyPlayers.OnListChanged -= UpdateLobbyUI;
    }

    private void UpdateLobbyUI(NetworkListEvent<PlayerData> changeEvent)
    {
        RefreshLobbyUI();
    }

    private void RefreshLobbyUI()
    {
        if (lobbyListText == null)
        {
            Debug.LogError("ไม่ได้ใส่ PlayerList ในช่อง Lobby List Text!");
            return;
        }

        if (GameManagerNetwork.Instance == null || GameManagerNetwork.Instance.LobbyPlayers == null)
        {
            Debug.LogWarning("LobbyPlayers ยังไม่พร้อม");
            return;
        }

        StringBuilder sb = new StringBuilder();

        foreach (PlayerData data in GameManagerNetwork.Instance.LobbyPlayers)
        {
            string displayName = data.PlayerName.ToString();

            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = "Player";
            }

            // ใช้ RGB เท่านั้น ป้องกัน Alpha = 00
            Color playerColor = data.PlayerColor;
            playerColor.a = 1f;

            string hexColor = ColorUtility.ToHtmlStringRGB(playerColor);

            sb.Append("<color=#");
            sb.Append(hexColor);
            sb.Append(">");
            sb.Append(EscapeRichText(displayName));
            sb.AppendLine("</color>");
        }

        lobbyListText.gameObject.SetActive(true);
        lobbyListText.enabled = true;
        lobbyListText.richText = true;
        lobbyListText.text = sb.ToString();

        Debug.Log($"PlayerList อัปเดตแล้ว | จำนวน: " + $"{GameManagerNetwork.Instance.LobbyPlayers.Count} | " + $"ข้อความ: {lobbyListText.text}");
    }

    private string EscapeRichText(string value)
    {
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    // Cleanup
    private void OnDestroy()
    {
        if (waitForGameManagerCoroutine != null)
        {
            StopCoroutine(waitForGameManagerCoroutine);
            waitForGameManagerCoroutine = null;
        }

        if (hostButton != null)
            hostButton.onClick.RemoveListener(StartHost);

        if (clientButton != null)
            clientButton.onClick.RemoveListener(StartClient);

        if (colorButton != null)
            colorButton.onClick.RemoveListener(ChangeColor);

        if (nameInputField != null)
            nameInputField.onValueChanged.RemoveListener(OnNameChanged);

        if (copyRoomCodeButton != null)
            copyRoomCodeButton.onClick.RemoveListener(CopyRoomCode);

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;

            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnSceneLoadCompleted;
            }
        }

        UnsubscribeLobbyList();
    }
}