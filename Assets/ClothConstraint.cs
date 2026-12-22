using UnityEngine;

/// <summary>
/// Distance constraint between two cloth particles.
///
/// C(x_i, x_j) = |x_i - x_j| - L0 = 0
/// </summary>
public class ClothConstraint
{
    public ClothParticle particleA;
    public ClothParticle particleB;

    /// <summary>
    /// Rest length of the constraint.
    /// </summary>
    public float restLength;
    public float stiffness = 1f;

    public ClothConstraint(
        ClothParticle particleA,
        ClothParticle particleB)
    {
        this.particleA = particleA;
        this.particleB = particleB;

        restLength =
            Vector3.Distance(
                particleA.position,
                particleB.position);
    }

    /// <summary>
    /// Solve the distance constraint.
    /// </summary>
    public void Solve()
    {
        // Written per component: this is the solver's hottest loop,
        // and Vector3 operators are slow under Mono.
        Vector3 a = particleA.position;
        Vector3 b = particleB.position;

        float dx = a.x - b.x;
        float dy = a.y - b.y;
        float dz = a.z - b.z;

        float distance =
            Mathf.Sqrt(dx * dx + dy * dy + dz * dz);

        // Avoid division by zero.
        if (distance < 1e-8f)
            return;

        // A fixed particle has inverseMass = 0, so it never moves.
        float wA = particleA.inverseMass;
        float wB = particleB.inverseMass;

        float wSum = wA + wB;

        // Both particles are fixed.
        if (wSum <= 0.0f)
            return;

        // Constraint:
        //
        // C = |xA - xB| - L0
        //
        float C = distance - restLength;

        // PBD position correction.
        //
        // Δλ = -C / (wA + wB)
        //
        // Divided by the distance to normalize (dx, dy, dz).
        //
        float lambda = -stiffness * C / (wSum * distance);

        float sA = wA * lambda;
        float sB = wB * lambda;

        a.x += sA * dx;
        a.y += sA * dy;
        a.z += sA * dz;

        b.x -= sB * dx;
        b.y -= sB * dy;
        b.z -= sB * dz;

        particleA.position = a;
        particleB.position = b;
    }
}
