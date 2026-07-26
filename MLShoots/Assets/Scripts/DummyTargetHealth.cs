using UnityEngine;

public class DummyTargetHealth : MonoBehaviour
{
    public int maxHealth = 3;

    private int currentHealth;
    private Renderer rend;
    private Collider col;

    public bool IsAlive => currentHealth > 0;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
        col = GetComponent<Collider>();
        ResetHealth();
    }

    // Call this from the Agent's OnEpisodeBegin so the dummy comes back "alive" each episode
    public void ResetHealth()
    {
        currentHealth = maxHealth;
        if (rend != null) rend.enabled = true;
        if (col != null) col.enabled = true;
    }

    // Returns true if this specific hit was the killing blow (so the Agent can give a kill bonus)
    public bool TakeDamage(int amount)
    {
        if (!IsAlive) return false;

        currentHealth -= amount;
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            if (rend != null) rend.enabled = false;
            if (col != null) col.enabled = false;
            return true; // killed
        }
        return false;
    }
}