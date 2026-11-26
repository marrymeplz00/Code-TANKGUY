using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class TankMovementNetwork : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float speed = 12f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Stun")]
    [SerializeField] private float defaultStunDuration = 0.5f;

    [Header("Engine Audio")]
    [SerializeField] private AudioSource movementAudio;
    [SerializeField] private AudioClip engineIdling;
    [SerializeField] private AudioClip engineDriving;
    [SerializeField] private float pitchRange = 0.2f;

    [Header("Player")]
    [SerializeField] private TextMeshProUGUI nameDisplay;
    [SerializeField] private GameObject tankBodyParent;

    private Rigidbody rb;
    private bool canMove = true;
    private float movementInput;
    private float turnInput;

    private float serverMovementInput;
    private float serverTurnInput;

    private float inputTimer;
    private const float InputSendRate = 0.05f;

    private float originalPitch;

    private bool isStunned;

    public bool IsStunned => isStunned;

    private readonly NetworkVariable<FixedString128Bytes> playerName = new NetworkVariable<FixedString128Bytes>("Unnamed", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<Color> playerColor = new NetworkVariable<Color>(Color.white, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly List<Material> materialInstances = new();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        if (rb == null)
        {
            Debug.LogError($"[{name}] ไม่พบ Rigidbody!");
        }
    }

    // Netwwork Spawn
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerName.OnValueChanged += OnPlayerNameChanged;
        playerColor.OnValueChanged += OnPlayerColorChanged;

        SetupMaterials();

        OnPlayerNameChanged(playerName.Value, playerName.Value);
        OnPlayerColorChanged(playerColor.Value, playerColor.Value);

        if (movementAudio != null)
        {
            originalPitch = movementAudio.pitch;

            if (IsOwner)
            {
                movementAudio.clip = engineIdling;
                movementAudio.Play();
            }
        }

        if (IsServer)
        {
            serverMovementInput = 0f;
            serverTurnInput = 0f;
            isStunned = false;
        }

        canMove = true;

        Debug.Log($"TankMovement Spawned | " + $"ClientId: {OwnerClientId} | " + $"IsOwner: {IsOwner} | " + $"IsServer: {IsServer}");
    }

    // ตั้งค่าการเคลื่อนที่
    public void SetCanMove(bool value)
    {
        canMove = value;

        if (!value)
        {
            movementInput = 0f;
            turnInput = 0f;

            if (IsServer)
            {
                serverMovementInput = 0f;
                serverTurnInput = 0f;
            }

            if (movementAudio != null && movementAudio.clip != engineIdling)
            {
                movementAudio.clip = engineIdling;
                movementAudio.Play();
            }
        }

        Debug.Log($"TankMovement | " + $"Player {OwnerClientId} | " + $"CanMove = {canMove}");
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (!canMove)
        {
            movementInput = 0f;
            turnInput = 0f;

            return;
        }

        RaceManager raceManager = FindFirstObjectByType<RaceManager>();

        // เฉพาะ Map1 เท่านั้นที่ใช้ RaceManager
        if (raceManager != null && !raceManager.RaceStarted)
        {
            movementInput = 0f;
            turnInput = 0f;

            if (movementAudio != null && movementAudio.clip != engineIdling)
            {
                movementAudio.clip = engineIdling;
                movementAudio.Play();
            }

            return;
        }

        ReadInput();

        inputTimer += Time.deltaTime;

        if (inputTimer >= InputSendRate)
        {
            inputTimer = 0f;

            SendInputRpc(movementInput, turnInput);
        }

        UpdateEngineAudio();
    }

    private void FixedUpdate()
    {
        // Server เท่านั้นที่ขยับ Rigidbody
        if (!IsServer)
            return;

        if (rb == null)
            return;

        if (!canMove)
        {
            serverMovementInput = 0f;
            serverTurnInput = 0f;

            return;
        }

        RaceManager raceManager = FindFirstObjectByType<RaceManager>();

        // เฉพาะ Map1 เท่านั้นที่ใช้ RaceManager
        if (raceManager != null && !raceManager.RaceStarted)
        {
            serverMovementInput = 0f;
            serverTurnInput = 0f;

            return;
        }

        if (isStunned)
            return;

        MoveTank();
        RotateTank();
    }

    private void ReadInput()
    {
        movementInput = 0f;
        turnInput = 0f;

        if (Keyboard.current == null)
            return;

        // W = เดินหน้า
        if (Keyboard.current.wKey.isPressed)
        {
            movementInput += 1f;
        }

        // S = ถอยหลัง
        if (Keyboard.current.sKey.isPressed)
        {
            movementInput -= 1f;
        }

        // A = หมุนซ้าย
        if (Keyboard.current.aKey.isPressed)
        {
            turnInput -= 1f;
        }

        // D = หมุนขวา
        if (Keyboard.current.dKey.isPressed)
        {
            turnInput += 1f;
        }
    }

    [Rpc(SendTo.Server)]
    private void SendInputRpc(float movement, float turn)
    {
        if (!canMove)
        {
            serverMovementInput = 0f;
            serverTurnInput = 0f;
            return;
        }

        serverMovementInput = Mathf.Clamp(movement, -1f, 1f);
        serverTurnInput = Mathf.Clamp(turn, -1f, 1f);

        Debug.Log($"SERVER INPUT | " + $"Client: {OwnerClientId} | " + $"Movement: {serverMovementInput} | " + $"Turn: {serverTurnInput}");
    }

    private void MoveTank()
    {
        if (Mathf.Abs(serverMovementInput) < 0.01f)
            return;

        Vector3 movement = transform.forward * serverMovementInput * speed * Time.fixedDeltaTime;

        rb.MovePosition(rb.position + movement);
    }

    // การหมุน
    private void RotateTank()
    {
        if (Mathf.Abs(serverTurnInput) < 0.01f)
            return;

        float rotation = serverTurnInput * turnSpeed * Time.fixedDeltaTime;

        rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, rotation, 0f));
    }

    // ระบบสตั้น
    public void Stun(float duration)
    {
        if (!IsServer)
            return;

        if (duration <= 0f)
        {
            duration = defaultStunDuration;
        }

        StopAllCoroutines();

        StartCoroutine(StunCoroutine(duration));
    }

    private IEnumerator StunCoroutine(float duration)
    {
        isStunned = true;

        serverMovementInput = 0f;
        serverTurnInput = 0f;

        SetStunClientRpc(true);

        yield return new WaitForSeconds(duration);

        isStunned = false;

        SetStunClientRpc(false);
    }

    [ClientRpc]
    private void SetStunClientRpc(bool stunned)
    {
        isStunned = stunned;
    }

    // เสียงต่างๆ
    private void UpdateEngineAudio()
    {
        if (movementAudio == null)
            return;

        bool isMoving = Mathf.Abs(movementInput) > 0.1f || Mathf.Abs(turnInput) > 0.1f;

        AudioClip targetClip = isMoving ? engineDriving : engineIdling;

        if (movementAudio.clip == targetClip)
            return;

        movementAudio.clip = targetClip;

        movementAudio.pitch = Random.Range(originalPitch - pitchRange, originalPitch + pitchRange);

        movementAudio.Play();
    }

    private void SetupMaterials()
    {
        materialInstances.Clear();

        if (tankBodyParent == null)
            return;

        MeshRenderer[] renderers = tankBodyParent.GetComponentsInChildren<MeshRenderer>();

        foreach (MeshRenderer renderer in renderers)
        {
            Material[] materials = renderer.materials;

            foreach (Material material in materials)
            {
                if (material != null)
                {
                    materialInstances.Add(material);
                }
            }
        }
    }

    // ชื่อผู้เล่น
    private void OnPlayerNameChanged(FixedString128Bytes oldName, FixedString128Bytes newName)
    {
        if (nameDisplay != null)
        {
            nameDisplay.text = newName.ToString();
        }
    }

    // สีผู้เล่น
    private void OnPlayerColorChanged(Color oldColor, Color newColor)
    {
        foreach (Material material in materialInstances)
        {
            if (material != null)
            {
                material.color = newColor;
            }
        }
    }

    // ตั้งค่าข้อมูลผู้เล่น
    public void SetPlayerInfo(string newName, Color newColor)
    {
        if (!IsServer)
            return;

        playerName.Value = newName;
        playerColor.Value = newColor;
    }

    public override void OnNetworkDespawn()
    {
        playerName.OnValueChanged -= OnPlayerNameChanged;
        playerColor.OnValueChanged -= OnPlayerColorChanged;

        base.OnNetworkDespawn();
    }
}