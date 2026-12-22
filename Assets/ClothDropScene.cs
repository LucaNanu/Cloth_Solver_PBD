using UnityEngine;

/// <summary>
/// Controls the "cloth drop" scene: a horizontal, unpinned cloth falls
/// under gravity onto a cube or a sphere.
///
/// The obstacle can be changed in the Inspector or with the on-screen
/// button; changing it during Play mode restarts the drop.
/// </summary>
public class ClothDropScene : MonoBehaviour
{
    public enum ObstacleShape { Cube, Sphere }

    [Header("Obstacle")]
    public ObstacleShape shape = ObstacleShape.Sphere;

    public GameObject cube;
    public GameObject sphere;

    [Header("Cloth")]
    public ClothDemo clothDemo;

    [Tooltip("Show the buttons in the Game view.")]
    public bool showButtons = true;

    private ObstacleShape appliedShape;
    private ClothLogger logger;

    private void Awake()
    {
        logger = clothDemo.GetComponent<ClothLogger>();
        ApplyShape();
    }

    private void Update()
    {
        // A sweep must keep the same obstacle for all its runs.
        if (shape != appliedShape && !IsSweeping)
        {
            ApplyShape();
            Restart();
        }
    }

    /// <summary>Drop the cloth again from its initial position.</summary>
    public void Restart()
    {
        clothDemo.ResetSimulation();
    }

    /// <summary>Switch obstacle; Update() then restarts the drop.</summary>
    public void ToggleShape()
    {
        shape = shape == ObstacleShape.Cube
            ? ObstacleShape.Sphere
            : ObstacleShape.Cube;
    }

    private bool IsSweeping => logger != null && logger.IsSweeping;

    // The solver ignores colliders on inactive objects.
    private void ApplyShape()
    {
        cube.SetActive(shape == ObstacleShape.Cube);
        sphere.SetActive(shape == ObstacleShape.Sphere);
        appliedShape = shape;
    }

    private void OnGUI()
    {
        if (!showButtons || IsSweeping)
            return;

        // Placed below the ClothLogger buttons.
        if (GUI.Button(new Rect(10, 80, 200, 30), $"Obstacle: {shape}"))
            ToggleShape();

        if (GUI.Button(new Rect(10, 115, 200, 30), "Restart"))
            Restart();
    }
}
