using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Two modes, chosen with the "Sweep" checkbox / on-screen button:
///
/// - Sweep OFF (normal play): the cloth runs interactively via
///   ClothDemo. "Start logging" writes cloth_log.csv.
///
/// - Sweep ON: runs a batch of simulations with different solver
///   parameters until the end, one CSV per run:
///   ClothLogs/YYYYMMDD_cloth_log_it{iterations}_dt{timeStep}_sub{substeps}.csv
///   Then the scene goes back to normal play.
/// </summary>
[RequireComponent(typeof(ClothSystem))]
[RequireComponent(typeof(ClothDemo))]
public class ClothLogger : MonoBehaviour
{
    [Serializable]
    public struct RunConfig
    {
        [Min(1)] public int iterations;
        [Min(0.0001f)] public float timeStep;   // frame step [s]
        [Min(1)] public int substeps;           // solver steps per frame step

        public RunConfig(int iterations, float timeStep, int substeps)
        {
            this.iterations = iterations;
            this.timeStep = timeStep;
            this.substeps = substeps;
        }
    }

    [Header("Mode")]
    [Tooltip("ON: run the parameter sweep when Play starts. " +
             "OFF: play the simulation normally. " +
             "Also switchable with the on-screen button.")]
    public bool runSweep = false;

    [Tooltip("Show the buttons in the Game view.")]
    public bool showButtons = true;

    [Header("Sweep")]
    [Tooltip("Leave empty to use the default sweep " +
             "(iterations x time step, plus substeps vs iterations).")]
    public List<RunConfig> runs = new List<RunConfig>();

    [Tooltip("Every run lasts at least this long [s].")]
    [Min(0.0f)] public float minDuration = 10.0f;

    [Tooltip("Hard limit if the cloth never comes to rest [s].")]
    [Min(0.0f)] public float maxDuration = 30.0f;

    [Tooltip("At rest when every particle is slower than this [m/s].")]
    [Min(0.0f)] public float restSpeed = 0.01f;

    [Tooltip("Folder, relative to the project root.")]
    public string outputFolder = "ClothLogs";

    [Tooltip("Write one CSV row every this many simulated seconds. " +
             "Same for every run, so the logs can be compared row by row.")]
    [Min(0.001f)] public float sampleInterval = 0.02f;

    [Tooltip("Solver steps computed per rendered frame. " +
             "Higher = faster sweep, less responsive Editor.")]
    [Min(1)] public int stepsPerFrame = 50;

    public bool IsSweeping { get; private set; }
    public bool IsLogging => file != null;
    public string Status { get; private set; } = "idle";

    private StreamWriter file;          // normal-play log
    private ClothSystem cloth;
    private ClothDemo demo;
    private Coroutine sweep;

    private void Start()
    {
        cloth = GetComponent<ClothSystem>();
        demo = GetComponent<ClothDemo>();

        if (runSweep)
            StartSweep();
    }

    // ============================================================
    // MODE SWITCH
    // ============================================================

    /// <summary>Button: switch between normal play and the sweep.</summary>
    public void ToggleSweep()
    {
        if (IsSweeping)
            StopSweep();
        else
            StartSweep();
    }

    public void StartSweep()
    {
        if (IsSweeping)
            return;

        StopLogging();
        runSweep = true;
        sweep = StartCoroutine(RunSweep());
    }

    /// <summary>Cancel the sweep and go back to normal play.</summary>
    public void StopSweep()
    {
        if (sweep != null)
            StopCoroutine(sweep);

        sweep = null;
        runSweep = false;
        FinishSweep("cancelled");
    }

    private void FinishSweep(string status)
    {
        sweepFile?.Close();
        sweepFile = null;

        Status = status;
        Debug.Log($"[ClothLogger] {Status}");

        // Back to normal play from the initial state.
        cloth.Initialize();
        demo.enabled = true;
        IsSweeping = false;
    }

    // ============================================================
    // NORMAL-PLAY LOGGING
    // ============================================================

    public void ToggleLogging()
    {
        if (IsLogging) StopLogging();
        else StartLogging();
    }

    public void StartLogging()
    {
        if (IsLogging || IsSweeping)
            return;

        file = new StreamWriter("cloth_log.csv");
        file.WriteLine("time,meanError,maxError");
    }

    public void StopLogging()
    {
        file?.Close();
        file = null;
    }

    private void LateUpdate()
    {
        if (!IsLogging)
            return;

        ConstraintError(out float mean, out float max);
        file.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}",
            Time.time, mean, max));
    }

    // ============================================================
    // PARAMETER SETS
    // ============================================================

    public static List<RunConfig> DefaultRuns()
    {
        var list = new List<RunConfig>();

        // 1) Iterations x time step: stiffness of PBD depends on both.
        int[] iterationValues = { 1, 5, 10, 40 };
        float[] timeSteps = { 0.02f, 0.01f, 0.005f };

        foreach (float dt in timeSteps)
            foreach (int it in iterationValues)
                list.Add(new RunConfig(it, dt, 1));

        // 2) "Small Steps" (Macklin et al. 2019): same cost per frame,
        //    10 substeps x 1 iteration vs 1 step x 10 iterations.
        //    (it10_dt0.010_sub1 is already in the grid above.)
        list.Add(new RunConfig(1, 0.01f, 10));

        return list;
    }

    // ============================================================
    // SWEEP
    // ============================================================

    private StreamWriter sweepFile;

    private IEnumerator RunSweep()
    {
        IsSweeping = true;
        demo.enabled = false;   // the logger drives the simulation now

        List<RunConfig> configs =
            runs.Count > 0 ? runs : DefaultRuns();

        string folder = Path.Combine(
            Directory.GetCurrentDirectory(), outputFolder);
        Directory.CreateDirectory(folder);

        string date = DateTime.Now.ToString("yyyyMMdd");

        for (int r = 0; r < configs.Count; r++)
        {
            RunConfig cfg = configs[r];
            string path = Path.Combine(folder, FileName(date, cfg));

            Status = $"run {r + 1}/{configs.Count}: {Path.GetFileName(path)}";
            Debug.Log($"[ClothLogger] {Status}");

            yield return RunOne(cfg, path);
        }

        sweep = null;
        runSweep = false;
        FinishSweep($"done: {configs.Count} runs in {folder}");
    }

    private static string FileName(string date, RunConfig c)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}_cloth_log_it{1}_dt{2:0.000}_sub{3}.csv",
            date, c.iterations, c.timeStep, c.substeps);
    }

    private IEnumerator RunOne(RunConfig cfg, string path)
    {
        // Same initial state for every run.
        cloth.Initialize();

        var solver = new PBDSolver(cloth, cfg.iterations)
        {
            gravity = demo.useGravity ? Physics.gravity : Vector3.zero,
            externalAcceleration = demo.externalAcceleration,
            damping = demo.damping,
            colliders = demo.colliders,
            collisionMargin = demo.collisionMargin,
            friction = demo.friction,
        };

        float subDt = cfg.timeStep / cfg.substeps;

        sweepFile = new StreamWriter(path);
        sweepFile.WriteLine("# iterations=" + cfg.iterations +
                       ", timeStep=" + cfg.timeStep.ToString(CultureInfo.InvariantCulture) +
                       ", substeps=" + cfg.substeps +
                       ", damping=" + demo.damping.ToString(CultureInfo.InvariantCulture) +
                       ", gust=" + cloth.gust);
        sweepFile.WriteLine("time,meanError,maxError,maxSpeed,kineticEnergy,minY,contacts");

        float time = 0.0f;
        float nextSample = 0.0f;
        int stepsThisFrame = 0;

        WriteRow(sweepFile, time);
        nextSample += sampleInterval;

        while (true)
        {
            for (int s = 0; s < cfg.substeps; s++)
                solver.Step(subDt);

            time += cfg.timeStep;

            // Small epsilon so float drift doesn't skip a sample.
            if (time + 1e-6f >= nextSample)
            {
                WriteRow(sweepFile, time);
                nextSample += sampleInterval;
            }

            bool atRest = MaxSpeed() < restSpeed;

            if ((time >= minDuration && atRest) ||
                time >= maxDuration)
            {
                WriteRow(sweepFile, time);
                sweepFile.WriteLine($"# end time={time.ToString("0.000", CultureInfo.InvariantCulture)}, atRest={atRest}");
                break;
            }

            stepsThisFrame += cfg.substeps;
            if (stepsThisFrame >= stepsPerFrame)
            {
                stepsThisFrame = 0;
                cloth.UpdateMesh();   // show progress
                yield return null;
            }
        }

        sweepFile.Close();
        sweepFile = null;
    }

    // ============================================================
    // MEASUREMENTS
    // ============================================================

    private void ConstraintError(out float mean, out float max)
    {
        // Relative stretch error of the distance constraints.
        float sum = 0f;
        max = 0f;
        foreach (var c in cloth.constraints)
        {
            float e = Mathf.Abs(Vector3.Distance(
                c.particleA.position, c.particleB.position) - c.restLength) / c.restLength;
            sum += e;
            max = Mathf.Max(max, e);
        }
        mean = sum / cloth.constraints.Count;
    }

    private void WriteRow(StreamWriter f, float time)
    {
        ConstraintError(out float mean, out float maxError);

        float maxSpeed = 0f, kinetic = 0f, minY = float.MaxValue;
        int contacts = 0;
        foreach (var p in cloth.particles)
        {
            float v = p.velocity.magnitude;
            maxSpeed = Mathf.Max(maxSpeed, v);
            kinetic += 0.5f * p.mass * v * v;
            minY = Mathf.Min(minY, p.position.y);
            if (p.inContact) contacts++;
        }

        f.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0:0.0000},{1},{2},{3},{4},{5},{6}",
            time, mean, maxError, maxSpeed, kinetic, minY, contacts));
    }

    private float MaxSpeed()
    {
        float max = 0f;
        foreach (var p in cloth.particles)
            max = Mathf.Max(max, p.velocity.magnitude);
        return max;
    }

    // ============================================================
    // BUTTONS
    // ============================================================

    private void OnGUI()
    {
        if (!showButtons)
            return;

        string sweepLabel = IsSweeping ? "Sweep: ON (click to stop)" : "Sweep: OFF (click to run)";
        if (GUI.Button(new Rect(10, 10, 200, 30), sweepLabel))
            ToggleSweep();

        if (IsSweeping)
        {
            GUI.Label(new Rect(10, 45, 600, 25), Status);
        }
        else
        {
            string logLabel = IsLogging ? "Stop logging" : "Start logging";
            if (GUI.Button(new Rect(10, 45, 200, 30), logLabel))
                ToggleLogging();
        }
    }

    private void OnDestroy()
    {
        StopLogging();
        sweepFile?.Close();
    }
}
