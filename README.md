# Unity ML-Agents Shooter

A reinforcement learning project built with **Unity ML-Agents (PPO)**, where a single agent learns — entirely through trial and error, with no hand-coded behavior trees or pathfinding — to navigate an arena, avoid obstacles, manage an ammo economy, fight an enemy, and complete an objective, all within one continuous episode.



https://github.com/user-attachments/assets/f1d53a26-ed70-40f8-b9fb-b95d00ad1a75




---

## 📌 Overview

Most reinforcement learning tutorials train a single, simple behavior — walk to a goal, balance a ball. This project stacks multiple competing objectives (survival, resource management, combat, and an objective) into one agent, and solves the harder problem of getting a single policy to learn all of them **in the correct priority order** — fight first, objective second — without the easiest reward (rushing the objective) swallowing the harder ones.

None of the agent's behavior is scripted. Obstacle avoidance, resource-seeking, aiming, and objective-completion are all emergent, learned through staged reward shaping and curriculum training rather than hand-coded logic like A* or a NavMesh.

---

## ✨ Features

- Obstacle avoidance via a Ray Perception Sensor (raycast-based perception) — not a NavMesh or A*, this is a *learned* behavior
- Full ammo economy: the agent starts with zero ammo and physically cannot fire until it locates and collects a pickup
- Line-of-sight-gated combat — the agent only locks onto and fires at the enemy when it has genuine line of sight, and shots are blocked by walls (no "wallhack" perception or shooting-through-obstacles)
- Distance-aware shot feedback — distinct penalties for a shot blocked by a wall vs. a shot fired out of range vs. a clean miss, so the agent learns *why* a shot failed
- Objective gating — the main goal gives zero reward and cannot end the episode until the enemy is defeated, enforcing "fight first" at the reward level
- Stacked combo bonuses for completing multiple objectives in a single episode
- Component-based agent architecture (composition over one monolithic script) — movement, combat, pickup, and objective logic are fully separated, each independently testable and reusable
- Centralized reward tuning via a single shared `RewardConfig` ScriptableObject, instead of magic numbers scattered across scripts
- Curriculum-trained: one model progressively resumed across isolated sub-task stages rather than trained on the full task from scratch

---

## 🛠️ Technologies Used

- Unity (C#)
- Unity ML-Agents Toolkit (PPO)
- Python / `mlagents-learn` for training
- TensorBoard, including custom per-milestone stats (ammo collected, enemy defeated, goal reached) tracked via `StatsRecorder` for clearer curriculum debugging than aggregate reward alone

---

## 📂 Project Structure

```
unity-mlagents-shooter/
│
├── Assets/
│   ├── Scripts/
│   │   ├── MoveToGoalAgent.cs       # ML-Agents entry point; orchestrates the components below
│   │   ├── AgentMovement.cs         # Rigidbody movement, rotation/aiming, wall-collision penalty
│   │   ├── AgentCombat.cs           # Ammo, shooting, line-of-sight checks, hit/kill rewards
│   │   ├── AgentPickup.cs           # Ammo pickup collection and approach shaping
│   │   ├── AgentGoal.cs             # Objective logic, gated behind the enemy being defeated
│   │   ├── ArenaSpawner.cs          # Spawn positioning, wall-avoidance, arena bounds
│   │   ├── RewardConfig.cs          # ScriptableObject holding every tunable reward/penalty value
│   │   ├── TrainingStage.cs         # Curriculum stage enum (PickupOnly / CombatOnly / GoalOnly / FullMission)
│   │   └── DummyTargetHealth.cs     # Health/damage handling for the enemy target
│   └── Scenes/                      # Training arena scene
│
├── config.yaml                      # PPO hyperparameters + behavior config for mlagents-learn
├── results/                         # Training runs, checkpoints (.onnx), TensorBoard logs
└── README.md
```

---

## 🧠 How the Agent Learns (Curriculum)

Throwing the full combined task at an untrained network doesn't work well in practice — the agent reliably discovers the easiest reward (rushing straight to the objective) and never learns to fight or gather resources at all. Instead, the same model is trained through a sequence of isolated stages, each resumed into the next via `mlagents-learn ... --resume`:

| Stage | What's being taught | Episode ends when... |
|---|---|---|
| `PickupOnly` | Navigate to and collect the ammo pickup | Ammo is collected |
| `CombatOnly` | Get ammo, then find and defeat the enemy | The enemy is defeated |
| `GoalOnly` | Pure goal-seeking, in isolation | The goal is reached |
| `FullMission` | Everything together, in the correct priority order | The goal is reached *after* the enemy is defeated |

Observation and action shapes stay identical across every stage — only the reward function and episode-termination logic change per stage — which is what makes resuming the same model between stages possible instead of retraining a fresh network each time.

---

## ⚙️ Installation

Clone this repository.
```bash
git clone https://github.com/Sagamyn/unity-mlagents-shooter.git
```

Install the ML-Agents Python package.
```bash
pip install mlagents
```

Open the project in Unity and load the training scene.

---

## 🚀 Usage

### Training a stage
Set `Training Stage` in the Inspector on the `MoveToGoalAgent` component to the stage you want to train, then run:
```bash
mlagents-learn config.yaml --run-id=<your-run-id>
```
Press Play in the Unity Editor once training starts.

### Advancing to the next curriculum stage
Switch `Training Stage` in the Inspector, keep the **same** `--run-id`, and resume:
```bash
mlagents-learn config.yaml --run-id=<your-run-id> --resume
```
This continues training the same model's weights into the next stage rather than starting over.

### Testing a trained model
Drag the exported `.onnx` from `results/<run-id>/` into the `Model` field on the agent's Behavior Parameters component, set Behavior Type to `Default`, and press Play — no `mlagents-learn` process needed.

---

## 📈 Results

Training progress is tracked via TensorBoard, including per-milestone custom stats (fraction of episodes reaching each goal) rather than cumulative reward alone, since aggregate reward is hard to interpret for a multi-stage task.

<img width="500" height="500" alt="Screenshot 2026-07-30 211429" src="https://github.com/user-attachments/assets/1ce8021f-cafc-4aff-ac3e-201f402bff88" />

| Stage | Milestone tracked | Result |
|---|---|---|
| `PickupOnly` | `Custom/CollectedAmmo` | Plateaued near 0.9 |
| `CombatOnly` | `Custom/KilledDummy` | Plateaued near 0.65 |
| `FullMission` | `Custom/ReachedGoal` | In progress — see Known Limitations |

### What these numbers mean
- **Ammo collection and combat both converged cleanly** as isolated skills — each stage's dedicated milestone climbed steadily and plateaued, confirming the sub-skill was genuinely learned rather than accidentally stumbled into.
- **The combined-task goal-reaching milestone initially plateaued far too low (~5%)** the first time `FullMission` was attempted directly after `CombatOnly`. Root cause: the goal-seeking behavior had never been individually trained — it only ever appeared gated inside the hardest, most crowded stage, with too little dedicated exploration time to be discovered from scratch. Fixed by adding the `GoalOnly` stage into the curriculum before returning to `FullMission`.

---

## 🔍 Known Limitations

- **Goal-seeking under the combined task needs its own dedicated pretraining stage** — skipping straight from `CombatOnly` to `FullMission` is not enough; a skill only reliably exists in the network if it was directly rewarded in isolation at some point, not just bundled into a harder combined task.
- **Reward tuning is sensitive to arena scale** — enlarging the arena (e.g. doubling its size) changes effective travel distances and can require re-tuning `Max Step` and Ray Perception Sensor length; values tuned for one arena size don't automatically transfer to another.
- Obstacle avoidance is a learned behavior, not a guaranteed one — unlike NavMesh/A*, there's no hard guarantee against occasionally clipping a wall corner, though a direct wall-collision penalty was added specifically to reduce this.
- Currently single-agent (one learner vs. one static enemy) — multi-agent self-play (multiple agents fighting each other) is planned but not yet implemented; see Roadmap.

---

## 🗺️ Roadmap

This single-agent environment is a deliberate stepping stone toward a multi-agent combat game:

- [ ] Scale from 1 static enemy to multiple learning agents (5-agent free-for-all)
- [ ] Self-play training (ML-Agents' built-in `self_play` config) so agents train against each other/past versions of themselves
- [ ] Cover-taking and positioning behavior
- [ ] "Last agent standing" then races for the objective, matching the original design goal this project was built toward

---

## 🤝 Contributing

Contributions, suggestions, and improvements are welcome.
If you'd like to contribute, feel free to fork the repository and submit a pull request.
