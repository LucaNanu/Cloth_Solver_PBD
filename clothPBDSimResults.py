"""Plot the results of the cloth simulation logs.

Saves three figures:
    mean_error.png        mean error over time, one panel per time step
    final_mean_error.png  mean error at FINAL_TIME vs iterations / dt
    final_speed.png       maximum particle speed at FINAL_TIME vs iterations / dt

Usage:
    python clothPBDSimResults.py [folder] [-o output_folder] [--show]

Requires: pip install pandas matplotlib
Text is rendered with LaTeX if it is installed (MiKTeX, TeX Live) together with
the packages matplotlib needs (cm-super, type1cm, underscore), otherwise with
matplotlib's built-in math renderer and the same Computer Modern font.
"""
import argparse
import re
import shutil
import subprocess
from pathlib import Path

import matplotlib.pyplot as plt
import pandas as pd


def latex_ready():
    """True if LaTeX and the packages matplotlib needs are installed.

    With a package missing, MiKTeX silently downloads it when latex runs
    (cm-super is large), and the script looks frozen.
    """
    if not all(map(shutil.which, ("latex", "dvipng", "kpsewhich"))):
        return False
    try:
        return all(
            subprocess.run(["kpsewhich", package], capture_output=True,
                           text=True, timeout=10).stdout.strip()
            for package in ("type1ec.sty", "type1cm.sty", "underscore.sty"))
    except (OSError, subprocess.TimeoutExpired):
        return False


# ---- Settings to customise -------------------------------------------------
LOG_FOLDER = "ClothLogsResults"  # default folder with the .csv files
FINAL_TIME = 10.0               # [s] instant of the "final" values;
                                # None = last row of each simulation
LOG_SCALE = True                # logarithmic error and speed axes
USE_LATEX = latex_ready()       # set to False to disable
# ----------------------------------------------------------------------------

plt.rcParams.update({
    "text.usetex": USE_LATEX,
    "font.family": "serif",
    "font.serif": ["Computer Modern Roman"] if USE_LATEX else ["cmr10"],
    "mathtext.fontset": "cm",
    "axes.formatter.use_mathtext": True,
    "font.size": 12,
})


def read_log(path):
    """Return the settings and the data of one simulation."""
    with open(path, encoding="utf-8-sig") as f:
        header = f.readline()
    # "# iterations=10, timeStep=0.01, ..." -> {"iterations": "10", ...}
    settings = dict(re.findall(r"(\w+)=([^,\s]+)", header))
    data = pd.read_csv(path, comment="#")
    data["meanError"] *= 100  # relative error -> percent
    return {
        "iterations": int(settings["iterations"]),
        "dt": float(settings["timeStep"]),
        "substeps": int(settings["substeps"]),
        "data": data,
    }


def final_value(run, column):
    """Value of a column at FINAL_TIME (closest sample)."""
    data = run["data"]
    if FINAL_TIME is None:
        return data[column].iloc[-1]
    return data.loc[(data["time"] - FINAL_TIME).abs().idxmin(), column]


def plot_error_over_time(runs, output):
    steps = sorted({run["dt"] for run in runs})
    iterations = sorted({run["iterations"] for run in runs})

    fig, axes = plt.subplots(1, len(steps), figsize=(5 * len(steps), 4.5),
                             sharey=True, squeeze=False, layout="constrained")
    for run in runs:
        error = run["data"]["meanError"]
        if LOG_SCALE:
            error = error.where(error > 0)  # zero cannot be drawn on a log axis
        label = rf"$n_\mathrm{{it}} = {run['iterations']}$"
        if run["substeps"] > 1:
            label += rf", $n_\mathrm{{sub}} = {run['substeps']}$"
        axes[0, steps.index(run["dt"])].plot(
            run["data"]["time"], error, label=label,
            color=f"C{iterations.index(run['iterations'])}",
            linestyle="--" if run["substeps"] > 1 else "-")

    for ax, dt in zip(axes[0], steps):
        ax.set(title=rf"$\Delta t = {dt:g}\ \mathrm{{s}}$",
               xlabel=r"Time $t$ $[\mathrm{s}]$")
        if LOG_SCALE:
            ax.set_yscale("log")
        ax.grid(alpha=0.3)
        ax.legend(fontsize=10)
    axes[0, 0].set_ylabel(r"Mean error $[\%]$")
    fig.savefig(output, dpi=200)


def plot_final_values(runs, column, ylabel, output):
    """Final value of a column vs iterations, one line per time step."""
    fig, ax = plt.subplots(figsize=(7, 5), layout="constrained")
    groups = sorted({(run["dt"], run["substeps"]) for run in runs})
    for i, (dt, substeps) in enumerate(groups):
        points = sorted(
            # A run with substeps does iterations * substeps per time step.
            (run["iterations"] * substeps, final_value(run, column))
            for run in runs if (run["dt"], run["substeps"]) == (dt, substeps))
        label = rf"$\Delta t = {dt:g}\ \mathrm{{s}}$"
        if substeps > 1:
            label += rf", $n_\mathrm{{sub}} = {substeps}$"
        ax.plot(*zip(*points), marker="osD^v"[i % 5], label=label)

    ax.set(ylabel=ylabel,
           xlabel=r"Iterations per time step $n_\mathrm{it}$")
    if LOG_SCALE:
        ax.set_yscale("log")
    if FINAL_TIME is None:
        ax.set_title("End of each simulation")
    else:
        ax.set_title(rf"$t = {FINAL_TIME:g}\ \mathrm{{s}}$")
    ax.grid(alpha=0.3)
    ax.legend()
    fig.savefig(output, dpi=200)


def main():
    parser = argparse.ArgumentParser(description="Plot the cloth simulation logs.")
    parser.add_argument("folder", nargs="?", default=LOG_FOLDER)
    parser.add_argument("-o", "--output", default="plots", help="output folder")
    parser.add_argument("--show", action="store_true",
                        help="also open the figures (waits until they are closed)")
    args = parser.parse_args()

    runs = [read_log(path) for path in Path(args.folder).glob("*.csv")]
    if not runs:
        raise SystemExit(f"No .csv files found in '{args.folder}'")
    runs.sort(key=lambda run: (run["dt"], run["substeps"], run["iterations"]))

    output = Path(args.output)
    output.mkdir(parents=True, exist_ok=True)
    plot_error_over_time(runs, output / "mean_error.png")
    plot_final_values(runs, "meanError", r"Mean error $[\%]$",
                      output / "final_mean_error.png")
    plot_final_values(runs, "maxSpeed",
                      r"Maximum particle speed $[\mathrm{m/s}]$",
                      output / "final_speed.png")
    print(f"Figures saved in '{output}'")
    if args.show:
        plt.show()


if __name__ == "__main__":
    main()
