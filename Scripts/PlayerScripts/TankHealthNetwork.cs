using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using System.Collections;

public class TankHealthNetwork : NetworkBehaviour
{
    public float startingHealth = 100f;
    public Slider slider;
    public Image fillImage;
    public Color fullHealthColor = Color.green;
    public Color zeroHealthColor = Color.red;
    public GameObject explosionPrefab;

    public GameObject gameManager;

    private AudioSource _explosionAudio;
    private ParticleSystem _explosionParticles;


    [SerializeField] private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    [SerializeField] private NetworkVariable<bool> _isDead = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        _currentHealth.OnValueChanged += OnCurrentHealthChanged;
        _isDead.OnValueChanged += OnDeadChanged;

        gameManager = GameObject.Find("GameManager");

        if (IsServer)
        {
            _currentHealth.Value = startingHealth;
            _isDead.Value = false;
            StartCoroutine(AddPlayerAfterNextFrame());
        }

        SetHealthUI();
    }

    private IEnumerator AddPlayerAfterNextFrame()
    {
        yield return null;

        if (gameManager != null)
            gameManager.GetComponent<GameManagerNetwork>().AddPlayerServerRpc(NetworkObject);
    }

    private void Awake()
    {
        _explosionParticles = Instantiate(explosionPrefab).GetComponent<ParticleSystem>();
        _explosionAudio = _explosionParticles.GetComponent<AudioSource>();

        _explosionParticles.gameObject.SetActive(false);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Server)]
    public void TakeDamageServerRpc(float amount)
    {
        // ลดเลือด อัปเดต UI และตรวจสอบว่ารถถังตายหรือไม่
        _currentHealth.Value -= amount;

        SetHealthUI();

        if (_currentHealth.Value <= 0f && !_isDead.Value)
        {
            _isDead.Value = true;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Server)]
    public void HealServerRpc(float hp)
    {
        if (_currentHealth.Value + hp > startingHealth)
            _currentHealth.Value = startingHealth;
        else
            _currentHealth.Value += hp;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Server)]
    public void RespawnTankServerRpc()
    {
        if (!IsServer)
            return;

        _isDead.Value = false;
    }

    private void SetHealthUI()
    {
        // ปรับค่าและสีของแถบเลือด
        slider.value = _currentHealth.Value;
        fillImage.color = Color.Lerp(zeroHealthColor, fullHealthColor, _currentHealth.Value / startingHealth);
    }

    private void OnCurrentHealthChanged(float previousValue, float newValue)
    {
        SetHealthUI();
    }

    private void OnDeadChanged(bool previousValue, bool newValue)
    {
        if (newValue)
        {
            _explosionParticles.transform.position = this.transform.position;
            _explosionParticles.gameObject.SetActive(true);
            _explosionParticles.Play();

            _explosionAudio.Play();

            this.gameObject.SetActive(false);

            gameManager.GetComponent<GameManagerNetwork>().SetPlayerServerRpc(NetworkObject);
        }
        else
        {
            this.gameObject.SetActive(true);
            _currentHealth.Value = startingHealth;
        }
    }

    [Rpc(SendTo.Owner)]
    public void ApplyExplosionForceRpc(Vector3 explosionPos, float force, float radius)
    {
        var rb = GetComponent<Rigidbody>();
        rb.AddExplosionForce(force, explosionPos, radius);
    }
}