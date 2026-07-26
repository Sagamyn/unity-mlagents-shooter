using UnityEngine;
using Unity.MLAgents;

// Handles the Rigidbody: velocity-based movement, rotation/aiming, and the collision
// penalty for physically touching a wall. Nothing about rewards' NUMBERS lives here --
// those come from RewardConfig -- this script only decides WHEN a penalty applies.
[RequireComponent(typeof(Rigidbody))]
public class AgentMovement : MonoBehaviour
{
    [Header("Movement")]
    public float speed = 3f;
    public float turnSpeed = 10f; // how fast it rotates to face aim/movement direction

    [Header("References")]
    public ArenaSpawner spawner; // used only to read wallLayer, for the collision penalty
    public RewardConfig rewardConfig;

    public Rigidbody Rb { get; private set; }
    private Agent agent;

    private void Awake()
    {
        Rb = GetComponent<Rigidbody>();
        agent = GetComponent<Agent>();

        // Freeze X/Z so it can't tip over, but leave Y free so it can turn to face
        // where it's shooting/moving.
        Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    public void ResetForEpisode()
    {
        Rb.velocity = Vector3.zero;
        Rb.angularVelocity = Vector3.zero;
    }

    // Drives movement through velocity (never write transform.position directly on a
    // non-kinematic Rigidbody -- that's what causes jitter). Returns the resulting
    // horizontal velocity so callers can check "was it moving this frame" if needed.
    public Vector3 Move(float moveX, float moveZ)
    {
        Vector3 horizontalVelocity = new Vector3(moveX, 0f, moveZ) * speed;
        horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, speed);
        Rb.velocity = new Vector3(horizontalVelocity.x, Rb.velocity.y, horizontalVelocity.z);
        return horizontalVelocity;
    }

    // Rotates toward aimDirection through the Rigidbody (MoveRotation), same physics-safe
    // approach as movement. Pass null to skip rotating this frame.
    public void Aim(Vector3? aimDirection)
    {
        if (!aimDirection.HasValue) return;

        Quaternion targetRot = Quaternion.LookRotation(aimDirection.Value, Vector3.up);
        Quaternion smoothedRot = Quaternion.Slerp(Rb.rotation, targetRot, turnSpeed * Time.deltaTime);
        Rb.MoveRotation(smoothedRot);
    }

    private void OnCollisionEnter(Collision collision)
    {
        // Direct penalty the instant it physically touches a wall -- a stronger, more
        // immediate teaching signal than the Ray Perception Sensor alone.
        if (spawner != null && ((1 << collision.gameObject.layer) & spawner.wallLayer) != 0)
        {
            agent.AddReward(-rewardConfig.wallCollisionPenalty);
        }
    }
}