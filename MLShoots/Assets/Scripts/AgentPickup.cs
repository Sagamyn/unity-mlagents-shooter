using UnityEngine;
using Unity.MLAgents;

// Handles the ammo pickup: spawning/visibility, distance-based approach shaping,
// and collection (which hands ammo over to AgentCombat).
public class AgentPickup : MonoBehaviour
{
    [Header("References")]
    public Transform pickup;
    public AgentCombat combat; // ammo goes here on collection

    [Header("Settings")]
    public float triggerDistance = 1f;

    public RewardConfig rewardConfig;

    public bool Collected { get; private set; }
    public Vector3 LocalPosition => pickup != null ? pickup.localPosition : Vector3.zero;

    private Agent agent;
    private Renderer pickupRenderer;
    private Collider pickupCollider;
    private float lastDistanceToPickup;

    private void Awake()
    {
        agent = GetComponent<Agent>();
        if (pickup != null)
        {
            pickupRenderer = pickup.GetComponent<Renderer>();
            pickupCollider = pickup.GetComponent<Collider>();
        }
    }

    public void ResetForEpisode(Vector3 localPosition)
    {
        Collected = false;

        if (pickup != null)
        {
            pickup.localPosition = localPosition;
            if (pickupRenderer != null) pickupRenderer.enabled = true;
            if (pickupCollider != null) pickupCollider.enabled = true;
        }

        lastDistanceToPickup = pickup != null
            ? Vector3.Distance(transform.localPosition, pickup.localPosition)
            : 0f;
    }

    // Small reward for closing distance toward the pickup while it's still uncollected.
    public void ApplyApproachShaping(Vector3 agentLocalPosition, float weight = 0.05f)
    {
        if (pickup == null || Collected) return;

        float distanceToPickup = Vector3.Distance(agentLocalPosition, pickup.localPosition);
        agent.AddReward((lastDistanceToPickup - distanceToPickup) * weight);
        lastDistanceToPickup = distanceToPickup;
    }

    // Call every step. Returns true the moment it's collected THIS call.
    public bool CheckCollection(Vector3 agentLocalPosition)
    {
        if (pickup == null || Collected) return false;

        float distance = Vector3.Distance(agentLocalPosition, pickup.localPosition);
        if (distance < triggerDistance)
        {
            Collected = true;
            agent.AddReward(rewardConfig.pickupReward);
            if (combat != null) combat.AddAmmo(combat.ammoPerPickup);

            if (pickupRenderer != null) pickupRenderer.enabled = false;
            if (pickupCollider != null) pickupCollider.enabled = false;
            return true;
        }
        return false;
    }
}