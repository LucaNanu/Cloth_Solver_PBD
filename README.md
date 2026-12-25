# Cloth Solver PBD

A Unity project that simulates a cloth with **Position-Based Dynamics (PBD)**. The solver is written from scratch in C#, without Unity's built-in cloth or rigidbody physics, to explore what the method can do and where its limits are.

The cloth is a 30 × 30 grid of particles (3 × 3 m, 0.3 kg) connected by distance constraints and drawn as a mesh updated every frame.

**Requirements:** Unity `6000.2.10f1` (URP). The images and textures are stored with [Git LFS](https://git-lfs.com/).

## Scenes

Open one of the scenes in `Assets/Scenes` and press Play.

### `ClothHanging`: hanging cloth, with recording

![The hanging cloth seen from above, with its shadow on the floor](Docs/cloth_hanging_side.png)

The cloth starts horizontal, pinned at two corners, then swings down and settles under gravity.

| Option | Where | Effect |
|---|---|---|
| **Fix Top Left / Fix Top Right** | `ClothSystem` | Pin or release each corner, also during Play |
| **Gust** | `ClothSystem` | Switch a wind gust on or off, also during Play |
| **Start / Stop logging** | on-screen button | Record the constraint error to `cloth_log.csv` |
| **Sweep** | on-screen button | Run 13 simulations with different iterations, time steps and substeps, and write one CSV per run to `ClothLogs/` |

### `ClothDrop`: cloth falling on a sphere or a cube

![Cloth draped over a sphere (left) and a cube (right)](Docs/cloth_drop.png)

The cloth is horizontal with no pinned corners. It falls from 2.5 m onto an obstacle resting on the floor.

| Option | Where | Effect |
|---|---|---|
| **Obstacle** | on-screen button, or **Shape** on `Cloth Drop` | Switch between sphere and cube and restart the drop |
| **Restart** | on-screen button | Repeat the drop |

### Common parameters

These are on the `ClothDemo` component of the `Cloth` object: solver iterations, time step, gravity, damping, collision margin and friction.

## The physics behind the cloth

### Particles and constraints

Each particle $i$ has a position $\mathbf{x}_i$, a velocity $\mathbf{v}_i$ and an inverse mass $w_i = 1/m_i$. A pinned particle has $w_i = 0$, as if its mass were infinite, so no constraint can move it.

Particles are linked by three families of distance constraints:

| Constraint | Connects | Resists | Stiffness $k$ |
|---|---|---|---|
| Structural | horizontal and vertical neighbours | stretching | 1 |
| Shear | diagonal neighbours | in-plane distortion | 1 |
| Bending | particles two cells apart | folding | 0.1 |

### One simulation step

A force-based solver turns constraints into spring forces, which become unstable when the springs are stiff. PBD moves the **positions** directly until the constraints are satisfied, then derives the velocities from that movement. Each step of length $\Delta t$ does the following:

**1. Apply external forces and damping**

$$
\mathbf{v}_i \leftarrow (\mathbf{v}_i + \mathbf{a} \Delta t)  e^{-c \Delta t}
$$

where $\mathbf{a}$ is gravity plus any wind and $c$ is the damping coefficient.

**2. Predict the positions**

$$
\mathbf{p}_i = \mathbf{x}_i + \mathbf{v}_i \Delta t
$$

**3. Project the constraints**, repeated for a number of iterations. Each constraint is solved in turn and immediately uses the positions corrected by the previous ones (Gauss–Seidel).

**4. Update velocities and positions**

$$
\mathbf{v}_i = \frac{\mathbf{p}_i - \mathbf{x}_i}{\Delta t}, \qquad \mathbf{x}_i \leftarrow \mathbf{p}_i
$$

### Distance constraint

Two connected particles must stay at their rest distance $L_0$:

$$
C(\mathbf{p}_1, \mathbf{p}_2) = |\mathbf{p}_1 - \mathbf{p}_2| - L_0 = 0
$$

The correction acts along the line joining them and is shared according to the inverse masses, so the lighter particle moves more and momentum is conserved:

$$
\Delta\mathbf{p}_1 = -k \frac{w_1}{w_1 + w_2} C \mathbf{n}, \qquad \Delta\mathbf{p}_2 = +k \frac{w_2}{w_1 + w_2} C \mathbf{n}, \qquad \mathbf{n} = \frac{\mathbf{p}_1 - \mathbf{p}_2}{|\mathbf{p}_1 - \mathbf{p}_2|}
$$

### Collisions and friction

A collision is an inequality constraint: the particle must stay at least a margin $h$ (the cloth thickness) away from the surface, whose signed distance is $d$:

$$
C(\mathbf{p}) = d(\mathbf{p}) - h \ge 0
$$

It acts only when violated. The particle is pushed out along the radius of a sphere, or through the nearest face of a box. For particles in contact, the velocity into the surface is then removed, so there is no bounce, and the tangential velocity is multiplied by $1 - \mu$, where $\mu$ is the **Friction** parameter. This is a simplified model, not true Coulomb friction.

### Results

The next image shows the mean error at sufficient final time, $ t = 10\,s $ for simulations spanning from $ \Delta t = [0.005,0.01,0.02] $ and iterations per time step $ n_{\rm it} = [1, 5, 10, 40] $. The substeps is $ n_{\rm sub} = 1 $ for all simulations, apart for one where it is $ n_{\rm sub} = 10 $. The mean error (in \% in the figure) is computed as

$$
e_{\rm mean} = \frac{1}{N}\sum_{j=1}^{N} e_j,
$$

with the error for each particle $ j $ computed as

$$ 
e_j = \frac{\big|\,|\mathbf{x}_a - \mathbf{x}_b| - L_{0,j}\,\big|}{L_{0,j}},
$$

where $ \mathbf{x}_i, i \in \{ a,b \} $ is the position of the particle $ a $ or $ b $, $ L_{0,j} $ is the position. 

It is well evident that decreasing $ \Delta t $ or increasing the iterations per time step $ n_{\rm it} $ the mean error decreases. A simulation was performed with $ \Delta t = 0.01, n_{\rm sub} = 10 $ (green diamond). The augmentation of the substeps per iterations leads to high decreace of the mean error.

![Simuation mean error at 10s changing iterations and timestep](plots/final_mean_error.png)

However, the price to pay for high substeps is the higher maximum particle speed $ v_{\rm part} $, as it can be seen in the next figure with the green diamont marker. All the speed are evaluated at $ t = 10\,s $. In general, maintaining the same substeps and increasing $ n_{\rm it} $, the maximum particle speed decreases.

![Simulation final speed changing iterations and timestep](plots/final_speed.png)

### Limits of the model

- **Stiffness depends on the solver settings.** More iterations or smaller time steps make the cloth stiffer. The sweep in `ClothHanging` measures this effect.
- **Collisions are tested on particles only**, so a sharp corner can show slightly between them. A larger collision margin hides it.
- **There is no self-collision**, so folds can pass through each other.

### References

- M. Müller, B. Heidelberger, M. Hennix, J. Ratcliff, *Position Based Dynamics*, 2007
- M. Macklin et al., *Small Steps in Physics Simulation*, 2019

## Code

| File | Role |
|---|---|
| [`PBDSolver.cs`](Assets/PBDSolver.cs) | Simulation step and collisions |
| [`ClothConstraint.cs`](Assets/ClothConstraint.cs) | Distance constraint |
| [`ClothParticle.cs`](Assets/ClothParticle.cs) | State of a particle |
| [`ClothSystem.cs`](Assets/ClothSystem.cs) | Creates particles, constraints and mesh |
| [`ClothDemo.cs`](Assets/ClothDemo.cs) | Runs the simulation and holds its parameters |
| [`ClothDropScene.cs`](Assets/ClothDropScene.cs) | Obstacle choice and restart in `ClothDrop` |
| [`ClothLogger.cs`](Assets/ClothLogger.cs) | Recording and parameter sweep |

See [CHANGES.md](CHANGES.md) for the detailed development history.
