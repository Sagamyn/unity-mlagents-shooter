using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

// The ML-Agents entry point. Observations and actions NEVER change shape between
// training stages -- that's what makes --resume work across curriculum stages.
// Only which sub-systems get to award reward / end the episode changes, based on
// trainingStage.
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(AgentMovement))]
[RequireComponent(typeof(AgentCombat))]
[RequireComponent(typeof(AgentPickup))]
[RequireComponent(typeof(AgentGoal))]
public class MoveToGoalAgent : Agent
{
    [Header("Arena")]
    public ArenaSpawner spawner;

    [Header("Training Mode")]
    public TrainingStage trainingStage = TrainingStage.PickupOnly;
    // Recommended progression: PickupOnly -> CombatOnly -> FullMission.
    // Switch this in the Inspector between training sessions, then run
    // mlagents-learn with --resume (same run-id) to continue the SAME model
    // into the next stage instead of starting over.

    private AgentMovement movement;
    private AgentCombat combat;
    private AgentPickup pickup;
    private AgentGoal goal;

    public override void Initialize()
    {
        movement = GetComponent<AgentMovement>();
        combat = GetComponent<AgentCombat>();
        pickup = GetComponent<AgentPickup>();
        goal = GetComponent<AgentGoal>();
    }

    public override void OnEpisodeBegin()
    {
        // Log the PREVIOUS episode's outcome before resetting anything below.
        Academy.Instance.StatsRecorder.Add("Custom/CollectedAmmo", pickup.Collected ? 1f : 0f);
        Academy.Instance.StatsRecorder.Add("Custom/KilledDummy", combat.DummyKilledThisEpisode ? 1f : 0f);
        Academy.Instance.StatsRecorder.Add("Custom/ReachedGoal", goal.ReachedGoalThisEpisode ? 1f : 0f);

        movement.ResetForEpisode();

        // Spawn order matters: each one avoids the ones already placed.
        Vector3 agentPos = spawner.GetValidSpawnPosition(transform);
        transform.localPosition = agentPos;

        Vector3 targetPos = spawner.GetValidSpawnPosition(transform, agentPos);
        Vector3 pickupPos = spawner.GetValidSpawnPosition(transform, agentPos, targetPos);
        Vector3 dummyPos = spawner.GetValidSpawnPosition(transform, agentPos, targetPos, pickupPos);

        goal.ResetForEpisode(targetPos);
        pickup.ResetForEpisode(pickupPos);
        combat.SetDummyPosition(dummyPos);
        combat.ResetForEpisode();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        sensor.AddObservation(transform.localPosition); // 3 floats, [-arenaSize, arenaSize] in each axis
        sensor.AddObservation(goal.LocalPosition - transform.localPosition);

        sensor.AddObservation(pickup.LocalPosition - transform.localPosition);
        sensor.AddObservation(pickup.Collected ? 1f : 0f);

        sensor.AddObservation(combat.DummyLocalPosition - transform.localPosition);
        sensor.AddObservation(combat.IsDummyAlive ? 1f : 0f);
        sensor.AddObservation(combat.DummyKilledThisEpisode ? 1f : 0f);
        sensor.AddObservation(combat.NormalizedAmmo);
    }
    // Total: 3 + 3 + 3 + 1 + 3 + 1 + 1 + 1 = 16 -- set Behavior Parameters Space Size to 16.

    public override void OnActionReceived(ActionBuffers actions)
    {
        AddReward(-0.001f); // small per-step penalty so it learns to hurry, in every stage

        float moveX = actions.ContinuousActions[0];
        float moveZ = actions.ContinuousActions[1];
        bool wantsToShoot = actions.DiscreteActions[0] == 1;

        Vector3 horizontalVelocity = movement.Move(moveX, moveZ);

        // Lock-on only matters in stages where combat is active, and only when it HAS
        // ammo AND has genuine line of sight. Otherwise face movement direction.
        bool combatActive = trainingStage == TrainingStage.CombatOnly || trainingStage == TrainingStage.FullMission;
        Vector3? aimDirection = null;
        bool canLockOn = combatActive && pickup.Collected && combat.HasLineOfSightToDummy();
        if (canLockOn)
        {
            Vector3 toEnemy = combat.enemyDummy.position - transform.position;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude > 0.01f) aimDirection = toEnemy.normalized;
        }
        else if (horizontalVelocity.sqrMagnitude > 0.01f)
        {
            aimDirection = horizontalVelocity.normalized;
        }
        movement.Aim(aimDirection);

        bool episodeEnded;
        switch (trainingStage)
        {
            case TrainingStage.PickupOnly:
                episodeEnded = RunPickupOnlyStage();
                break;
            case TrainingStage.CombatOnly:
                episodeEnded = RunCombatOnlyStage(wantsToShoot);
                break;
            case TrainingStage.GoalOnly:
                episodeEnded = RunGoalOnlyStage();
                break;
            default:
                episodeEnded = RunFullMissionStage(wantsToShoot);
                break;
        }

        if (episodeEnded) return;

        // Always-on safety nets, regardless of stage.
        if (spawner.IsOutOfBounds(transform.localPosition))
        {
            SetReward(-1.0f);
            EndEpisode();
            return;
        }

        if (transform.localPosition.y < -1f)
        {
            SetReward(-1.0f);
            EndEpisode();
        }
    }

    // --- Stage 1: just learn to find and grab the ammo pickup ---
    private bool RunPickupOnlyStage()
    {
        pickup.ApplyApproachShaping(transform.localPosition);

        if (pickup.CheckCollection(transform.localPosition))
        {
            EndEpisode();
            return true;
        }
        return false;
    }

    // --- Stage 2: grab ammo (already learned), then learn to fight the dummy ---
    private bool RunCombatOnlyStage(bool wantsToShoot)
    {
        bool killedThisShot = combat.ProcessShootInput(wantsToShoot);
        if (killedThisShot)
        {
            EndEpisode();
            return true;
        }

        pickup.ApplyApproachShaping(transform.localPosition);
        combat.ApplyApproachShaping(transform.localPosition, pickup.Collected);
        pickup.CheckCollection(transform.localPosition);

        return false;
    }

    // --- Optional: pure goal-seeking in isolation, no combat/pickup involved ---
    private bool RunGoalOnlyStage()
    {
        bool reachedGoal = goal.Evaluate(
            transform.localPosition,
            unlocked: true, // always live in this stage, not gated behind a kill
            pickupCollected: false,
            dummyKilled: false
        );

        if (reachedGoal)
        {
            EndEpisode();
            return true;
        }
        return false;
    }

    // --- Final stage: the real task -- ammo, then combat, then the goal unlocks ---
    private bool RunFullMissionStage(bool wantsToShoot)
    {
        combat.ProcessShootInput(wantsToShoot); // episode doesn't end immediately on kill here

        pickup.ApplyApproachShaping(transform.localPosition);
        combat.ApplyApproachShaping(transform.localPosition, pickup.Collected);
        pickup.CheckCollection(transform.localPosition);

        bool goalUnlocked = combat.DummyKilledThisEpisode;
        bool reachedGoal = goal.Evaluate(
            transform.localPosition,
            goalUnlocked,
            pickup.Collected,
            combat.DummyKilledThisEpisode
        );

        if (reachedGoal)
        {
            EndEpisode();
            return true;
        }
        return false;
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var continuousActions = actionsOut.ContinuousActions;
        continuousActions[0] = Input.GetAxis("Horizontal");
        continuousActions[1] = Input.GetAxis("Vertical");

        var discreteActions = actionsOut.DiscreteActions;
        discreteActions[0] = Input.GetKey(KeyCode.Space) ? 1 : 0;
    }
}