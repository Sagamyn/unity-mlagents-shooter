using UnityEngine;

// This is your single source of truth for every reward/penalty number in the project.
// Create an instance via: right-click in Project window -> Create -> MoveToGoal -> Reward Config.
// Drag that ONE asset into every script below that has a "Reward Config" field --
// tune numbers here, never scattered across multiple scripts.
[CreateAssetMenu(fileName = "RewardConfig", menuName = "MoveToGoal/Reward Config")]
public class RewardConfig : ScriptableObject
{
    [Header("Goal")]
    public float goalReward = 1.0f;
    public float goalTriggerDistance = 1f;

    [Header("Pickup / Ammo")]
    public float pickupReward = 0.3f;
    public float pickupTriggerDistance = 1f;
    public float noAmmoAttemptPenalty = 0.01f;

    [Header("Combat")]
    public float hitReward = 0.2f;
    public float killReward = 2.0f;
    public float wallCollisionPenalty = 0.05f;
    public float shotBlockedByWallPenalty = 0.02f;
    public float shotOutOfRangePenalty = 0.02f;

    [Header("Combos")]
    public float ammoGoalComboBonus = 0.5f;
    public float killAndGoalComboBonus = 8f;

    [Header("General")]
    public float perStepPenalty = 0.001f;
}