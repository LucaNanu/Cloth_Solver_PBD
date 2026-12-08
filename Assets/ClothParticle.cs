using UnityEngine;

/// <summary>
/// State of a single particle of the cloth.
/// </summary>
public class ClothParticle
{
    public Vector3 position;
    public Vector3 previousPosition;
    public Vector3 velocity;

    public float mass;
    public float inverseMass;

    public bool isFixed;

    // Collision state, rebuilt every solver step.
    public bool inContact;
    public Vector3 contactNormal;

    public ClothParticle(
        Vector3 position,
        float mass,
        bool isFixed = false)
    {
        this.position = position;
        this.previousPosition = position;


        this.mass = mass;
        this.isFixed = isFixed;

        inverseMass = isFixed || mass <= 0.0f
            ? 0.0f
            : 1.0f / mass;
    }

    /// <summary>
    /// Pin or release the particle at runtime. inverseMass must be
    /// updated too: the constraints use it, so a released particle
    /// with inverseMass = 0 would still behave as pinned.
    /// </summary>
    public void SetFixed(bool value)
    {
        isFixed = value;

        inverseMass = isFixed || mass <= 0.0f
            ? 0.0f
            : 1.0f / mass;

        if (isFixed)
            velocity = Vector3.zero;
    }

    public void SetPosition(Vector3 newPosition)
    {
        position = newPosition;
        previousPosition = newPosition;
        velocity = Vector3.zero;
    }
}