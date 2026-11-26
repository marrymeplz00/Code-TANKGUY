using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class LobbyUI : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TextMeshProUGUI playerListText;
    [SerializeField] private Button startGameButton;

    private void Start()
    {
        UpdateStartButton();
    }

    // ปุ่มเริ่มเกม
    private void UpdateStartButton()
    {
        if (startGameButton == null)
            return;

        bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

        startGameButton.gameObject.SetActive(isHost);

        // ป้องกันการกดซ้ำ
        if (isHost)
        {
            startGameButton.onClick.RemoveListener(StartGame);
            startGameButton.onClick.AddListener(StartGame);
        }
    }

    // เริ่มเกม
    private void StartGame()
    {
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("ไม่พบ NetworkManager!");

            return;
        }

        if (!NetworkManager.Singleton.IsHost)
        {
            Debug.LogWarning("เฉพาะ Host เท่านั้นที่สามารถเริ่มเกมได้!");

            return;
        }

        if (!NetworkManager.Singleton.IsListening)
        {
            Debug.LogWarning("NetworkManager ยังไม่ได้ Start!");

            return;
        }

        Debug.Log("================================");

        Debug.Log("HOST กำลังเริ่มเกม...");

        Debug.Log("กำลังโหลด Scene: TankRace");

        Debug.Log("================================");


        NetworkManager.Singleton.SceneManager.LoadScene("Map1", LoadSceneMode.Single);
    }
}