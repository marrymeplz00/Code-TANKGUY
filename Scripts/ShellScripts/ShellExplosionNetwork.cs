using UnityEngine;
using Unity.Netcode;

public class ShellExplosionNetwork : NetworkBehaviour
{
    [Header("Attacker")]
    public TankShootingNetwork parent;

    private NetworkVariable<ulong> networkAttackerClientId = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [Header("Explosion Effect")]
    [SerializeField] private ParticleSystem explosionParticles;
    [SerializeField] private AudioSource explosionAudio;

    [Header("Stun")]
    [SerializeField] private float stunDuration = 0.5f;

    private bool hasHit = false;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            Invoke(nameof(DespawnShell), 2f);
        }
    }

    public void SetAttackerId(ulong clientId)
    {
        if (!IsServer)
            return;

        networkAttackerClientId.Value = clientId;
    }

    private void OnTriggerEnter(Collider other)
    {
        // Collision ตรวจเฉพาะ Server
        if (!IsServer)
            return;

        if (hasHit)
            return;

        // ค้นหาระบบเคลื่อนที่ของรถถังที่โดน
        TankMovementNetwork target = other.GetComponentInParent<TankMovementNetwork>();

        if (target == null)
            return;

        // ไม่ให้ยิงตัวเอง
        if (target.OwnerClientId == networkAttackerClientId.Value)
        {
            return;
        }

        hasHit = true;

        Debug.Log($"SHELL HIT | Attacker: {networkAttackerClientId.Value} | Target: {target.OwnerClientId} | Stun: {stunDuration}s");

        // สั่งให้รถถังเป้าหมายสตั้นจริง
        target.Stun(stunDuration);

        Vector3 hitPosition = transform.position;

        PlayExplosionClientRpc(hitPosition);

        DespawnShell();
    }

    private void DespawnShell()
    {
        if (!IsServer)
            return;

        CancelInvoke(nameof(DespawnShell));

        NetworkObject netObj = GetComponent<NetworkObject>();

        if (netObj == null)
            return;

        if (!netObj.IsSpawned)
            return;

        // Server เท่านั้นที่ Despawn NetworkObject
        netObj.Despawn(true);
    }

    [ClientRpc]
    private void PlayExplosionClientRpc(Vector3 explosionPosition)
    {
        if (explosionParticles != null)
        {
            ParticleSystem effect = Instantiate(explosionParticles, explosionPosition, Quaternion.identity);

            effect.transform.SetParent(null);
            effect.Play();

            Destroy(effect.gameObject, 3f);
        }

        if (explosionAudio != null)
        {
            explosionAudio.transform.position = explosionPosition;
            explosionAudio.Play();
        }
    }
}