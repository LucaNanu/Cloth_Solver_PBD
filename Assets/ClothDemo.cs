using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Main controller for the cloth PBD simulation.
/// </summary>
[RequireComponent(typeof(ClothSystem))]
public class ClothDemo : MonoBehaviour
{
    [Header("Simulation")]
    [Min(1)]
    public int solverIterations = 10;

    [Min(0.0001f)]
    public float fixedTimeStep = 0.01f;

    [Header("Forces")]
    public bool useGravity = true;

    public Vector3 externalAcceleration =
        Vector3.zero;

    [Header("Damping")]
    [Tooltip("Velocity damping coefficient k [1/s]. " +
             "Velocities decay as e^(-k t): the cloth " +
             "settles in roughly 3/k to 5/k seconds. " +
             "0 = no damping.")]
    [Min(0.0f)]
    public float damping = 1.0f;

    [Header("Collisions")]
    [Tooltip("Box / sphere colliders the cloth collides with. " +
             "If empty, every active one in the scene is used.")]
    public List<Collider> colliders =
        new List<Collider>();

    [Tooltip("Cloth thickness [m] kept above surfaces.")]
    [Min(0.0f)]
    public float collisionMargin = 0.01f;

    [Tooltip("0 = cloth slides freely, 1 = cloth sticks.")]
    [Range(0.0f, 1.0f)]
    public float friction = 0.5f;

    [Header("Release")]
    [Tooltip("Unpin both top corners once the hanging " +
             "cloth has come to rest.")]
    public bool releaseWhenSettled = true;

    [Tooltip("The cloth counts as at rest when every " +
             "particle is slower than this [m/s].")]
    [Min(0.0f)]
    public float settleSpeed = 0.05f;

    // [Tooltip("Minimum hanging time before release [s].")]
    // [Min(0.0f)]
    // public float minHangTime = 2.0f;

    [Header("Simulation control")]
    public bool simulate = true;

    private ClothSystem cloth;

    private PBDSolver solver;

    private float accumulatedTime;

    private float simulatedTime;

    // private bool released;

    // Last pin state applied, to detect Inspector toggles.
    private bool appliedFixTopLeft;
    private bool appliedFixTopRight;

    // Pins the scene started with, restored by ResetSimulation().
    private bool initialFixTopLeft;
    private bool initialFixTopRight;

    private void Awake()
    {
        cloth =
            GetComponent<ClothSystem>();

        solver =
            new PBDSolver(
                cloth,
                solverIterations);

        solver.gravity =
            useGravity
                ? Physics.gravity
                : Vector3.zero;

        solver.externalAcceleration =
            externalAcceleration;

        solver.damping =
            damping;

        if (colliders.Count == 0)
        {
            colliders.AddRange(
                FindObjectsByType<BoxCollider>(
                    FindObjectsSortMode.None));

            colliders.AddRange(
                FindObjectsByType<SphereCollider>(
                    FindObjectsSortMode.None));
        }

        solver.colliders = colliders;

        initialFixTopLeft = cloth.fixTopLeft;
        initialFixTopRight = cloth.fixTopRight;

        appliedFixTopLeft = cloth.fixTopLeft;
        appliedFixTopRight = cloth.fixTopRight;
    }

    private void Update()
    {
        if (!simulate)
            return;

        // Accumulate real elapsed time.
        accumulatedTime +=
            Time.deltaTime;

        // Avoid an excessive number of
        // simulation steps after a pause.
        accumulatedTime =
            Mathf.Min(
                accumulatedTime,
                0.1f);

        while (accumulatedTime >=
               fixedTimeStep)
        {
            solver.gravity =
                useGravity
                    ? Physics.gravity
                    : Vector3.zero;

            solver.externalAcceleration =
                externalAcceleration;

            // Read every step so the value can be
            // tuned live in the Inspector.
            solver.damping =
                damping;

            solver.collisionMargin =
                collisionMargin;

            solver.friction =
                friction;

            solver.Step(
                fixedTimeStep);

            accumulatedTime -=
                fixedTimeStep;

            simulatedTime +=
                fixedTimeStep;
        }

        UpdatePins();

        cloth.UpdateMesh();
    }

    // ============================================================
    // PINS / RELEASE
    // ============================================================

    private void UpdatePins()
    {
        // Automatic release once the hanging cloth is at rest.
        // if (releaseWhenSettled &&
        //     !released &&
        //     simulatedTime >= minHangTime &&
        //     MaxParticleSpeed() < settleSpeed)
        // {
        //     cloth.fixTopLeft = false;
        //     cloth.fixTopRight = false;
        //     released = true;
        // }

        // Push pin changes (automatic or from the Inspector
        // checkboxes) to the particles. Before, the checkboxes
        // were only read once, when the particles were created.
        if (cloth.fixTopLeft != appliedFixTopLeft ||
            cloth.fixTopRight != appliedFixTopRight)
        {
            cloth.ApplyPins();

            appliedFixTopLeft = cloth.fixTopLeft;
            appliedFixTopRight = cloth.fixTopRight;
        }
    }

    private float MaxParticleSpeed()
    {
        float max = 0.0f;

        foreach (ClothParticle particle in cloth.particles)
        {
            max = Mathf.Max(
                max,
                particle.velocity.magnitude);
        }

        return max;
    }

    // ============================================================
    // RESET
    // ============================================================

    public void ResetSimulation()
    {
        cloth.fixTopLeft = initialFixTopLeft;
        cloth.fixTopRight = initialFixTopRight;

        cloth.Initialize();

        accumulatedTime = 0.0f;
        simulatedTime = 0.0f;
        // released = false;

        appliedFixTopLeft = cloth.fixTopLeft;
        appliedFixTopRight = cloth.fixTopRight;
    }

    // ============================================================
    // GIZMOS
    // ============================================================

    private void OnDrawGizmosSelected()
    {
        if (cloth == null ||
            cloth.particles == null)
            return;

        foreach (ClothParticle particle
                 in cloth.particles)
        {
            if (particle.isFixed)
            {
                Gizmos.DrawSphere(
                    particle.position,
                    0.04f);
            }
        }
    }
}