using UnityEngine;
using Unity.MLAgents;

// Handles the main objective: distance shaping, the win condition, and the speed/combo
// bonuses. The "unlocked" gate (fight-first, objective-second) is decided by the caller
// (MoveToGoalAgent), not stored here -- this script just evaluates once told it's active.
public class AgentGoal : MonoBehaviour
{
    [Header("References")]
    public Transform target;

    public RewardConfig rewardConfig;

    public bool ReachedGoalThisEpisode { get; private set; }
    public Vector3 LocalPosition => target != null ? target.localPosition : Vector3.zero;

    private Agent agent;
    private float lastDistanceToGoal;
    private bool goalPhaseStarted;

    private void Awake()
    {
        agent = GetComponent<Agent>();
    }

    public void ResetForEpisode(Vector3 localPosition)
    {
        ReachedGoalThisEpisode = false;
        goalPhaseStarted = false;

        if (target != null) target.localPosition = localPosition;

        lastDistanceToGoal = target != null
            ? Vector3.Distance(transform.localPosition, target.localPosition)
            : 0f;
    }

    // unlocked = whether the goal should be considered live at all right now
    // (e.g. !combatOnlyMode && dummy already killed). Returns true if the goal was
    // reached THIS call -- the caller should EndEpisode() when it does.
    public bool Evaluate(Vector3 agentLocalPosition, bool unlocked, bool pickupCollected, bool dummyKilled)
    {
        if (!unlocked || target == null) return false;

        float distanceToGoal = Vector3.Distance(agentLocalPosition, target.localPosition);

        if (!goalPhaseStarted)
        {
            // First frame this gate opened -- snap instead of comparing to a stale
            // distance from back when the episode started.
            lastDistanceToGoal = distanceToGoal;
            goalPhaseStarted = true;
        }

        // Reward shaping: closing distance = small positive reward, moving away = small penalty.
        agent.AddReward((lastDistanceToGoal - distanceToGoal) * 0.1f);
        lastDistanceToGoal = distanceToGoal;

        if (distanceToGoal < rewardConfig.goalTriggerDistance)
        {
            float speedBonus = agent.MaxStep > 0
                ? Mathf.Clamp01(1f - ((float)agent.StepCount / agent.MaxStep))
                : 0f;

            float totalReward = rewardConfig.goalReward + speedBonus;
            if (pickupCollected) totalReward += rewardConfig.ammoGoalComboBonus;
            if (dummyKilled) totalReward += rewardConfig.killAndGoalComboBonus;

            ReachedGoalThisEpisode = true;
            agent.SetReward(totalReward);
            return true;
        }

        return false;
    }
}