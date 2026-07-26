using UnityEngine;
using Unity.MLAgents;

// Everything related to fighting the dummy: ammo economy, the shoot raycast, line-of-sight
// checking (for both shooting and lock-on/aiming), and approach shaping that pulls the
// agent toward the dummy once armed.
public class AgentCombat : MonoBehaviour
{
    [Header("References")]
    public Transform enemyDummy;
    public DummyTargetHealth enemyHealth;
    public ArenaSpawner spawner; // used only to read wallLayer

    [Header("Shooting")]
    public float shootRange = 10f;
    public float shootCooldown = 0.5f;
    public int shootDamage = 1;
    public LayerMask shootableLayer; // layer the dummy sits on
    public float outOfRangeCheckDistance = 50f; // long enough to cover any arena size

    [Header("Ammo")]
    public int startingAmmo = 0; // 0 means it MUST grab the pickup before it can shoot at all
    public int ammoPerPickup = 5;
    public int maxAmmo = 10;

    public RewardConfig rewardConfig;

    private Agent agent;
    private float shootCooldownTimer;
    private float lastDistanceToEnemy;
    private bool combatPhaseStarted;

    public int CurrentAmmo { get; private set; }
    public bool DummyKilledThisEpisode { get; private set; }
    public bool IsDummyAlive => enemyHealth != null && enemyHealth.IsAlive;
    public float NormalizedAmmo => maxAmmo > 0 ? (float)CurrentAmmo / maxAmmo : 0f;
    public Vector3 DummyLocalPosition => enemyDummy != null ? enemyDummy.localPosition : Vector3.zero;

    private void Awake()
    {
        agent = GetComponent<Agent>();
    }

    public void SetDummyPosition(Vector3 localPosition)
    {
        if (enemyDummy != null) enemyDummy.localPosition = localPosition;
    }

    public void ResetForEpisode()
    {
        CurrentAmmo = startingAmmo;
        shootCooldownTimer = 0f;
        DummyKilledThisEpisode = false;
        combatPhaseStarted = false;
        lastDistanceToEnemy = 0f;
        if (enemyHealth != null) enemyHealth.ResetHealth();
    }

    public void AddAmmo(int amount)
    {
        CurrentAmmo = Mathf.Min(CurrentAmmo + amount, maxAmmo);
    }

    // Checked only against walls -- used both for "can I lock on / face the dummy" and
    // could be reused for other perception checks later.
    public bool HasLineOfSightToDummy()
    {
        if (enemyDummy == null || !IsDummyAlive || spawner == null) return false;

        Vector3 origin = transform.position + Vector3.up * 0.5f;
        Vector3 toEnemy = enemyDummy.position - origin;
        float distance = toEnemy.magnitude;
        if (distance < 0.01f) return false;

        if (Physics.Raycast(origin, toEnemy.normalized, out RaycastHit hit, distance, spawner.wallLayer))
        {
            return false; // a wall is in the way
        }
        return true;
    }

    // Small reward for closing distance toward the dummy once armed -- gives a gradient
    // to follow instead of relying on random exploration to stumble into a kill.
    public void ApplyApproachShaping(Vector3 agentLocalPosition, bool pickupCollected, float weight = 0.05f)
    {
        if (enemyDummy == null || !IsDummyAlive || !pickupCollected) return;

        float distanceToEnemy = Vector3.Distance(agentLocalPosition, enemyDummy.localPosition);

        if (!combatPhaseStarted)
        {
            lastDistanceToEnemy = distanceToEnemy; // snap instead of comparing to a stale pre-ammo distance
            combatPhaseStarted = true;
        }

        agent.AddReward((lastDistanceToEnemy - distanceToEnemy) * weight);
        lastDistanceToEnemy = distanceToEnemy;
    }

    // Call once per decision step with whether the shoot action was requested.
    // Returns true only if THIS call landed the killing blow (useful for combat-only mode).
    public bool ProcessShootInput(bool wantsToShoot)
    {
        shootCooldownTimer -= Time.deltaTime;

        if (!wantsToShoot || shootCooldownTimer > 0f) return false;

        shootCooldownTimer = shootCooldown; // reset regardless of ammo

        if (CurrentAmmo <= 0)
        {
            agent.AddReward(-rewardConfig.noAmmoAttemptPenalty);
            Debug.Log("[Shoot] Tried to shoot with no ammo");
            return false;
        }

        CurrentAmmo--;
        return TryShoot();
    }

    private bool TryShoot()
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        Debug.DrawRay(origin, transform.forward * shootRange, Color.red, 0.2f); // visualize in Scene view

        // IMPORTANT: includes wallLayer, not just shootableLayer -- otherwise the ray
        // ignores walls entirely for this check and can hit the dummy right through one.
        int combinedMask = shootableLayer | spawner.wallLayer;

        if (Physics.Raycast(origin, transform.forward, out RaycastHit hit, shootRange, combinedMask))
        {
            DummyTargetHealth healthComp = hit.collider.GetComponent<DummyTargetHealth>();
            if (healthComp != null && healthComp.IsAlive)
            {
                bool killed = healthComp.TakeDamage(shootDamage);
                agent.AddReward(rewardConfig.hitReward);
                Debug.Log($"[Shoot] HIT dummy (killed this hit: {killed})");

                if (killed)
                {
                    agent.AddReward(rewardConfig.killReward);
                    DummyKilledThisEpisode = true;
                    Debug.Log("[Shoot] DUMMY KILLED");
                    return true;
                }
                return false;
            }
            else
            {
                // Hit something on the combined mask that isn't a live dummy -- almost
                // always means a wall blocked the shot before it could reach the dummy.
                agent.AddReward(-rewardConfig.shotBlockedByWallPenalty);
                Debug.Log($"[Shoot] Blocked by '{hit.collider.name}' -- reposition for a clear shot");
                return false;
            }
        }
        else
        {
            // No hit within shootRange. Check whether the dummy was actually in a clear
            // line of sight, just too far away -- that needs closing distance, not aim fixing.
            bool wasInSightButOutOfRange = false;
            if (IsDummyAlive)
            {
                if (Physics.Raycast(origin, transform.forward, out RaycastHit longHit, outOfRangeCheckDistance, combinedMask))
                {
                    DummyTargetHealth longHealthComp = longHit.collider.GetComponent<DummyTargetHealth>();
                    if (longHealthComp != null && longHealthComp == enemyHealth)
                    {
                        wasInSightButOutOfRange = true;
                    }
                }
            }

            if (wasInSightButOutOfRange)
            {
                agent.AddReward(-rewardConfig.shotOutOfRangePenalty);
                Debug.Log("[Shoot] In sight but out of range -- move closer");
            }
            else
            {
                Debug.Log("[Shoot] Fired and missed everything");
            }
            return false;
        }
    }
}