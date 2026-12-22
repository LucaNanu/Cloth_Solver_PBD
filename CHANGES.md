# Changes

Modifications made on top of the initial PBD cloth solver (see [README.md](README.md)).

## 1. Velocity damping — `PBDSolver.cs`, `ClothDemo.cs`

Before, the only force was gravity, so the cloth kept swinging and lost energy only through numerical error.

- New solver step **1b. Damp velocities**, right after the external forces are integrated:

  ```csharp
  particle.velocity *= Mathf.Exp(-damping * dt);
  ```

  This is the exact solution of `dv/dt = -k v` over one step, so velocities decay as `v(t) = v0 · e^(-k t)`.
  The exponential form keeps the decay independent of the time step and never reverses the velocity for large `k · dt`.
- New Inspector field **Damping** `k` [1/s] on `ClothDemo` (default `1.0`). The cloth settles in roughly `3/k`–`5/k` seconds.

## 2. Floor — scene and material

- Floor cube (`Terrain`) using a URP Lit material, `Assets/Materials/Floor_OldLinoleum_URP.mat`. It is built from the textures of the *Old Floor Linoleum FREE* pack (`OldFloor01_b_noSeams` albedo and normal map).
- The pack's own materials use the Built-in-only *Autodesk Interactive* shader, which renders incorrectly in URP.
- Tiling is `25 × 25`, so on the 100 m floor the texture repeats every 4 m.

## 3. Cloth–floor collision — `PBDSolver.cs`, `ClothParticle.cs`, `ClothDemo.cs`

- Collisions are an **inequality constraint** `C(x) = signedDistance(x) − margin ≥ 0`. They are projected inside the solver iteration loop, together with the distance constraints.
- `ProjectOutOfBox()`:
  - moves the particle into the box's local space, so any position, rotation or scale works;
  - computes the penetration on each axis in world units;
  - pushes the particle out through the nearest face, plus the margin.
- Contact response in the velocity update:
  - the normal velocity into the surface is removed (no bounce);
  - the tangential velocity is reduced by `friction`.
- `ClothParticle` gains `inContact` and `contactNormal`.
- New Inspector section **Collisions** on `ClothDemo`:
  - **Colliders** (empty = every `BoxCollider` in the scene);
  - **Collision Margin** (cloth thickness, default 0.01 m);
  - **Friction** (0–1).

## 4. Runtime pinning / release — `ClothParticle.cs`, `ClothSystem.cs`, `ClothDemo.cs`

- `ClothParticle.SetFixed(bool)` pins or releases a particle and also updates `inverseMass`, which the constraints use.
- `ClothSystem.ApplyPins()` re-applies *Fix Top Left* / *Fix Top Right*. `ClothDemo` calls it whenever those checkboxes change, so they also work during Play mode. Before, they were only read when the particles were created.
- An automatic "release when settled" option (settle speed / minimum hang time) was added. It is currently commented out in `ClothDemo.UpdatePins()`.

## 5. Wind gust — `PBDSolver.cs`, `ClothSystem.cs`

- Perlin-noise gust along +Z, with strength set by `PBDSolver.windStrength`.
- Switched on and off by the **Gust** checkbox on `ClothSystem`, read every step so it can be toggled live. `ClothSystem.ToggleGust()` can be linked to a UI Button.

## 6. Logger and multi-run parameter sweep — `ClothLogger.cs`

Two modes, selected with the **Run Sweep** checkbox or the on-screen button:

| Mode | Behaviour |
|---|---|
| **Sweep OFF** | Normal interactive play. The *Start/Stop logging* button writes `cloth_log.csv` (`time,meanError,maxError`). |
| **Sweep ON** | Runs every parameter set to the end, then returns to normal play. Can be cancelled with the button. |

Default parameter sets (13 runs):

| Study | Values | Purpose |
|---|---|---|
| Iterations | 1, 5, 10, 40 | PBD gets stiffer with more iterations |
| Time step | 0.02, 0.01, 0.005 s | Stiffness also depends on the time step |
| Substeps vs iterations | 10 substeps × 1 iteration vs 1 step × 10 iterations (dt 0.01) | Result of the *Small Steps* paper (Macklin et al. 2019) |

- Every run starts from the same initial state and uses the current damping, collision and gust settings.
- The simulation advances in **simulated time**, not frame time, so results don't depend on the frame rate.
- Each run lasts at least 10 s, then continues until the cloth is at rest (all particles < 0.01 m/s), up to 30 s.
- Output: `ClothLogs/YYYYMMDD_cloth_log_it{iterations}_dt{timeStep}_sub{substeps}.csv`
  - The first line records the run's settings.
  - Columns: `time, meanError, maxError, maxSpeed, kineticEnergy, minY, contacts`.
  - One row every 0.02 s of simulated time, the same for every run.
  - The last line records the end time and whether the cloth reached rest.
- *Runs*, duration, rest speed, sample interval and output folder are editable in the Inspector.

## 7. Cloth drop scene — `ClothDropScene.cs`, `PBDSolver.cs`, `ClothConstraint.cs`

- New scene `Assets/Scenes/ClothDrop.unity`: a horizontal cloth with no pinned corners starts at 2.5 m and falls onto a cube (1.2 m) or a sphere (1.5 m diameter) resting on the floor.
- The obstacle is chosen with the **Shape** field of `Cloth Drop` or the on-screen button; **Restart** repeats the drop.
- The solver now collides with `SphereCollider` as well as `BoxCollider`. Inactive objects are ignored.
- `ClothDemo.ResetSimulation()` restores the pins the scene started with, instead of always pinning both corners.
- Collisions are tested on particles only, so the scene uses a 0.04 m margin to keep the cube's edges from showing between particles. Friction is 0.9 because the cloth slowly slides off the sphere with 0.5.
- Collider transforms are read once per step and the distance constraint is written per component: about 36 → 12 ms per step (10 iterations, 3 colliders, in the Editor).
- Cloth self-collision is not modelled, so folds can pass through each other.

## Tooling

- Added the `com.unity.pipeline` package, so the Editor can be controlled from the Unity CLI (`unity status`, `unity command ...`).
