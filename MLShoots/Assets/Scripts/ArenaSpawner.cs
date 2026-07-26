using UnityEngine;

// Handles WHERE things spawn (avoiding walls and each other) and what "out of bounds" means.
// Other scripts (movement, combat) reference THIS component's wallLayer instead of having
// their own copy -- one field to set correctly, instead of three that could drift out of sync.
public class ArenaSpawner : MonoBehaviour
{
    [Header("Arena")]
    public float arenaSize = 4f;
    public float minSpawnDistance = 2f; // spawned things won't land closer than this to each other

    [Header("Obstacles")]
    public LayerMask wallLayer; // set this to whatever physics layer your walls use -- referenced by other scripts too
    public float spawnCheckRadius = 0.5f; // roughly the size of whatever's spawning

    // relativeTo is used to correctly convert local->world space if the agent sits under a parent (e.g. an Area object)
    public Vector3 GetValidSpawnPosition(Transform relativeTo, params Vector3[] mustBeFarFrom)
    {
        Vector3 localPos;
        int safety = 0;
        bool tooClose;
        do
        {
            localPos = new Vector3(
                Random.Range(-arenaSize, arenaSize),
                0.5f,
                Random.Range(-arenaSize, arenaSize)
            );

            tooClose = false;
            foreach (var other in mustBeFarFrom)
            {
                if (Vector3.Distance(localPos, other) < minSpawnDistance)
                {
                    tooClose = true;
                    break;
                }
            }

            safety++;
        } while ((IsInsideWall(relativeTo, localPos) || tooClose) && safety < 30);

        return localPos;
    }

    public bool IsInsideWall(Transform relativeTo, Vector3 localPos)
    {
        Vector3 worldPos = (relativeTo.parent != null) ? relativeTo.parent.TransformPoint(localPos) : localPos;
        return Physics.CheckSphere(worldPos, spawnCheckRadius, wallLayer);
    }

    public bool IsOutOfBounds(Vector3 localPos)
    {
        return Mathf.Abs(localPos.x) > arenaSize + 1 || Mathf.Abs(localPos.z) > arenaSize + 1;
    }
}