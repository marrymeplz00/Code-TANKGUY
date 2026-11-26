using UnityEngine;

public class Map2SpawnPoints : MonoBehaviour
{
    [SerializeField]
    private Transform[] spawnPoints;


    public Transform[] GetSpawnPoints()
    {
        return spawnPoints;
    }
}