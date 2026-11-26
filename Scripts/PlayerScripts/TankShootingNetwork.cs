using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine.InputSystem;

public class TankShootingNetwork : NetworkBehaviour
{
    [Header("Shell")]
    [SerializeField] private GameObject shellRB;
    [SerializeField] private Transform fireTransform;

    [Header("Aim UI")]
    [SerializeField] private Slider aimSlider;

    [Header("Audio")]
    [SerializeField] private AudioSource shootingAudio;
    [SerializeField] private AudioClip chargingClip;
    [SerializeField] private AudioClip fireClip;

    [Header("Launch Force")]
    [SerializeField] private float minLaunchForce = 15f;
    [SerializeField] private float maxLaunchForce = 30f;
    [SerializeField] private float maxChargeTime = 0.75f;

    private float currentLaunchForce;
    private float chargeSpeed;

    private bool isCharging;
    private bool hasFired;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        currentLaunchForce = minLaunchForce;

        chargeSpeed = (maxLaunchForce - minLaunchForce) / maxChargeTime;

        if (IsOwner && aimSlider != null)
        {
            aimSlider.minValue = minLaunchForce;
            aimSlider.maxValue = maxLaunchForce;
            aimSlider.value = minLaunchForce;
        }
    }

    private void Update()
    {
        // รับ Input เฉพาะเจ้าของ Tank
        if (!IsOwner)
            return;

        if (aimSlider == null)
        {
            Debug.LogError("TankShootingNetwork: Aim Slider ยังไม่ได้ Assign", this);
            return;
        }

        if (Mouse.current == null)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            StartCharging();
        }

        if (Mouse.current.leftButton.isPressed && isCharging)
        {
            Charge();
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame && isCharging)
        {
            Fire();
        }
    }

    private void StartCharging()
    {
        if (hasFired)
            return;

        isCharging = true;
        currentLaunchForce = minLaunchForce;
        aimSlider.value = currentLaunchForce;

        if (shootingAudio != null && chargingClip != null)
        {
            shootingAudio.clip = chargingClip;
            shootingAudio.Play();
        }
    }

    private void Charge()
    {
        currentLaunchForce += chargeSpeed * Time.deltaTime;
        currentLaunchForce = Mathf.Clamp(currentLaunchForce, minLaunchForce, maxLaunchForce);
        aimSlider.value = currentLaunchForce;
    }

    private void Fire()
    {
        if (hasFired)
            return;

        hasFired = true;
        isCharging = false;

        // เสียงยิง
        if (shootingAudio != null && fireClip != null)
        {
            shootingAudio.Stop();
            shootingAudio.clip = fireClip;
            shootingAudio.Play();
        }

        // ส่งคำสั่งยิงไป Server
        FireServerRpc(currentLaunchForce);

        // Reset Slider
        currentLaunchForce = minLaunchForce;
        aimSlider.value = minLaunchForce;

        // สามารถยิงครั้งต่อไป
        hasFired = false;
    }

    [ServerRpc]
    private void FireServerRpc(float launchForce)
    {
        // ฟังก์ชันนี้ทำงานบน Server เท่านั้น
        if (!IsServer)
            return;

        if (shellRB == null)
        {
            Debug.LogError("TankShootingNetwork: Shell RB ยังไม่ได้ Assign!", this);
            return;
        }

        if (fireTransform == null)
        {
            Debug.LogError("TankShootingNetwork: Fire Transform ยังไม่ได้ Assign!", this);
            return;
        }

        GameObject shellInstance = Instantiate(shellRB, fireTransform.position, fireTransform.rotation);

        NetworkObject networkObject = shellInstance.GetComponent<NetworkObject>();

        if (networkObject == null)
        {
            Debug.LogError("Shell prefab ไม่มี NetworkObject!", shellInstance);

            Destroy(shellInstance);
            return;
        }

        ShellExplosionNetwork shell = shellInstance.GetComponent<ShellExplosionNetwork>();

        if (shell == null)
        {
            Debug.LogError("Shell prefab ไม่มี ShellExplosionNetwork!", shellInstance);

    
            Destroy(shellInstance);
            return;
        }

        shell.SetAttackerId(OwnerClientId);

        networkObject.Spawn();

        NetworkRigidbody networkRigidbody = shellInstance.GetComponent<NetworkRigidbody>();

        if (networkRigidbody != null)
        {
            networkRigidbody.SetLinearVelocity(fireTransform.forward * launchForce);
        }
        else
        {
            Rigidbody rb = shellInstance.GetComponent<Rigidbody>();

            if (rb != null)
            {
                rb.linearVelocity = fireTransform.forward * launchForce;
            }
        }

        Debug.Log($"SERVER FIRE | Owner: {OwnerClientId} | Force: {launchForce}");
    }
}