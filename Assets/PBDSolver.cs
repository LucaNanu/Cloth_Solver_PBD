using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Basic Position Based Dynamics solver for cloth.
///
/// Algorithm:
///
/// 1. Apply external forces
/// 2. Integrate predicted velocity and damp it
/// 3. Predict positions
/// 4. Iteratively solve constraints
/// 5. Update velocities from corrected positions
/// </summary>
public class PBDSolver
{
    public int iterations = 10;

    public Vector3 gravity =
        new Vector3(0.0f, -9.81f, 0.0f);

    public Vector3 externalAcceleration =
        Vector3.zero;

    /// <summary>
    /// Linear velocity damping coefficient k [1/s].
    ///
    /// Models the air drag / internal friction that dissipates
    /// kinetic energy. Velocities decay as v(t) = v0 * e^(-k t),
    /// so the motion amplitude drops to ~5% after 3/k seconds.
    /// 0 = no damping (energy is only lost numerically).
    /// </summary>
    public float damping = 0.0f;

    /// <summary>
    /// Static box colliders the cloth collides with (e.g. the floor).
    /// </summary>
    public List<BoxCollider> colliders =
        new List<BoxCollider>();

    /// <summary>
    /// Distance [m] kept between particles and collider surfaces
    /// (cloth thickness). Avoids z-fighting with the floor.
    /// </summary>
    public float collisionMargin = 0.01f;

    /// <summary>
    /// Fraction of tangential velocity removed per step for
    /// particles in contact (0 = ice, 1 = full stick).
    /// </summary>
    public float friction = 0.5f;

    public float windStrength = 4f;
    private float time;

    private ClothSystem cloth;

    public PBDSolver(
        ClothSystem cloth,
        int iterations)
    {
        this.cloth = cloth;
        this.iterations = iterations;
    }

    public void Step(float dt)
    {
        time += dt;

        if (cloth == null)
            return;

        if (dt <= 0.0f)
            return;

        // ========================================================
        // 1. FORCE / VELOCITY INTEGRATION
        // ========================================================

        foreach (ClothParticle particle
                 in cloth.particles)
        {
            if (particle.isFixed)
                continue;

            Vector3 acceleration =
                gravity +
                externalAcceleration;

            // Gust on/off comes from the "Gust Flag" checkbox
            // on the ClothSystem component (read every step,
            // so it can be toggled during Play mode).
            if (cloth.gust)
            {
                float gust = Mathf.PerlinNoise(
                    particle.position.x * 1.5f + time,
                    particle.position.y * 1.5f) - 0.5f;
                acceleration += Vector3.forward * (windStrength * 2f * gust);
            }

            particle.velocity +=
                acceleration * dt;
        }

        // ========================================================
        // 1b. DAMP VELOCITIES
        // ========================================================
        //
        // Exact solution of dv/dt = -k v over one step:
        //
        //     v <- v * e^(-k dt)
        //
        // Using the exponential (instead of v *= 1 - k dt) keeps
        // the decay rate independent of the time step and never
        // flips the sign of v, even for large k * dt.

        if (damping > 0.0f)
        {
            float dampingFactor =
                Mathf.Exp(-damping * dt);

            foreach (ClothParticle particle
                     in cloth.particles)
            {
                if (particle.isFixed)
                    continue;

                particle.velocity *=
                    dampingFactor;
            }
        }

        // ========================================================
        // 2. PREDICT POSITIONS
        // ========================================================

        foreach (ClothParticle particle
                 in cloth.particles)
        {
            if (particle.isFixed)
                continue;

            particle.previousPosition =
                particle.position;

            particle.position +=
                particle.velocity * dt;
        }

        // ========================================================
        // 3. SOLVE CONSTRAINTS
        // ========================================================

        for (int iteration = 0;
             iteration < iterations;
             iteration++)
        {
            foreach (ClothConstraint constraint
                     in cloth.constraints)
            {
                constraint.Solve();
            }

            // Collisions are projected inside the loop, like any
            // other constraint, so distance constraints and
            // contacts converge together.
            SolveCollisions(iteration == 0);
        }

        // ========================================================
        // 4. UPDATE VELOCITIES
        // ========================================================

        foreach (ClothParticle particle
                 in cloth.particles)
        {
            if (particle.isFixed)
            {
                particle.velocity =
                    Vector3.zero;

                continue;
            }

            particle.velocity =
                (particle.position -
                 particle.previousPosition) / dt;

            // Contact response: no velocity into the surface,
            // and Coulomb-like friction on the sliding part.
            if (particle.inContact)
            {
                Vector3 n = particle.contactNormal;

                float vn =
                    Vector3.Dot(particle.velocity, n);

                Vector3 vNormal = vn * n;
                Vector3 vTangent =
                    particle.velocity - vNormal;

                if (vn < 0.0f)
                    vNormal = Vector3.zero;

                particle.velocity =
                    vNormal +
                    vTangent * (1.0f - friction);
            }
        }
    }

    // ============================================================
    // COLLISIONS
    // ============================================================

    /// <summary>
    /// Inequality constraint C(x) = signedDistance(x) - margin >= 0
    /// for every particle against every box. A particle inside a
    /// box (plus margin) is projected out along the face with the
    /// smallest penetration.
    /// </summary>
    private void SolveCollisions(bool resetContacts)
    {
        foreach (ClothParticle particle in cloth.particles)
        {
            if (resetContacts)
                particle.inContact = false;

            if (particle.isFixed)
                continue;

            foreach (BoxCollider box in colliders)
            {
                if (box == null || !box.enabled)
                    continue;

                ProjectOutOfBox(particle, box);
            }
        }
    }

    private void ProjectOutOfBox(
        ClothParticle particle,
        BoxCollider box)
    {
        Transform t = box.transform;
        Vector3 scale = t.lossyScale;

        // Particle in the box's local space, relative to its centre.
        Vector3 local =
            t.InverseTransformPoint(particle.position) -
            box.center;

        Vector3 half = box.size * 0.5f;

        // Per-axis penetration depth in world units (margin included).
        int bestAxis = -1;
        float bestDepth = float.MaxValue;

        for (int axis = 0; axis < 3; axis++)
        {
            float s = Mathf.Abs(scale[axis]);

            float depth =
                (half[axis] - Mathf.Abs(local[axis])) * s +
                collisionMargin;

            // Outside on this axis -> not colliding at all.
            if (depth <= 0.0f)
                return;

            if (depth < bestDepth)
            {
                bestDepth = depth;
                bestAxis = axis;
            }
        }

        // Push to the surface (+ margin) of the closest face.
        float sign = local[bestAxis] >= 0.0f ? 1.0f : -1.0f;
        float axisScale = Mathf.Abs(scale[bestAxis]);

        local[bestAxis] =
            sign * (half[bestAxis] + collisionMargin / axisScale);

        particle.position =
            t.TransformPoint(local + box.center);

        Vector3 localNormal = Vector3.zero;
        localNormal[bestAxis] = sign;

        particle.contactNormal =
            t.TransformDirection(localNormal).normalized;

        particle.inContact = true;
    }
}