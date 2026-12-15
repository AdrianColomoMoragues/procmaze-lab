"""
Backend de la pantalla "Resultados" de la aplicación WPF.

Dibuja las gráficas con el mismo estilo que plot_memoria.py (colores, fuentes, ejes) a partir
de las carpetas results/<experimento>/<fecha>/ del proyecto, y las guarda como imagen.

Uso (lo lanza WPF, con la carpeta del proyecto como directorio de trabajo):
    python graficas.py --tipo curva          --runs <carpeta> [<carpeta> ...] --salida grafico.png
                       [--metrica exito|pasos|recompensa|entropia] [--eje log|lineal] [--puntos 22] [--aleatorio]
    python graficas.py --tipo generalizacion --runs ... --salida grafico.png [--politica voraz|azar] [--aleatorio]
    python graficas.py --tipo barrido        --runs <carpeta con sweep.csv> --salida grafico.png
    python graficas.py --tipo tabla          --runs ...

    --salida acepta .png o .pdf (el PDF sirve para la memoria en LaTeX).
    --titulo cambia el título del gráfico.

Salida por stdout (una línea JSON):
    {"avisos": [...]}                        para los gráficos
    {"filas": [...], "avisos": [...]}        para la tabla
Los errores van por stderr y terminan con código 1.

Tipos de gráfico (equivalentes en el proyecto):
    curva           éxito/pasos/recompensa en entrenamiento frente a pasos (fig1 de la memoria y
                    gráfica comparativa de plot_results_html.py); entropía con updates.csv (fig2)
    generalizacion  niveles de entrenamiento frente a laberintos nuevos (fig4)
    barrido         mapas de calor del barrido de dos hiperparámetros (fig3)
    tabla           éxito voraz / con azar en entrenamiento y test (tabla_resumen.tex)
"""

import argparse
import json
import sys
import textwrap
import warnings
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
import pandas as pd  # noqa: E402
from matplotlib.colors import LinearSegmentedColormap  # noqa: E402

warnings.filterwarnings("ignore")

# ----------------------------------------------------------------------------- estilo (plot_memoria.py)
C1, C2, C3, C4 = "#257de0", "#f47230", "#00b894", "#6a4ce2"
COLORES = [C1, C2, C3, C4, "#e84393", "#c9a400", "#2d3436", "#00a8c6"]
TEXT, TEXT2, GRID = "#191919", "#666666", "#e6e6e6"
SEQ = LinearSegmentedColormap.from_list("azul", ["#f2f7fd", "#a9cbf2", "#257de0", "#0b3a73"])

plt.rcParams.update({
    "font.size": 8.5, "axes.titlesize": 9, "axes.labelsize": 8.5, "legend.fontsize": 7.5,
    "xtick.labelsize": 7.5, "ytick.labelsize": 7.5, "axes.edgecolor": "#bbbbbb",
    "axes.labelcolor": TEXT, "xtick.color": TEXT2, "ytick.color": TEXT2, "text.color": TEXT,
    "axes.spines.top": False, "axes.spines.right": False, "axes.grid": True,
    "grid.color": GRID, "grid.linewidth": 0.6, "lines.linewidth": 1.6, "legend.frameon": False,
    "figure.dpi": 150, "savefig.bbox": "tight", "pdf.fonttype": 42,
})
PCT = matplotlib.ticker.PercentFormatter(1.0, decimals=0)

AVISOS = []


def avisar(texto):
    AVISOS.append(texto)


def fallar(texto):
    sys.exit(texto)   # se escribe en stderr y termina con código 1


# ----------------------------------------------------------------------------- datos de una ejecución
class Ejecucion:
    """Una carpeta results/<experimento>/<fecha>/ con su config.json y sus CSV."""

    def __init__(self, carpeta):
        self.dir = Path(carpeta)
        if not (self.dir / "config.json").exists():
            fallar(f"No hay config.json en {self.dir}")
        self.config = json.loads((self.dir / "config.json").read_text(encoding="utf-8"))["config"]
        self.experimento = self.dir.parent.name
        self.fecha = self.dir.name
        self.etiqueta = self.experimento
        self._cache = {}

    @property
    def algoritmo(self):
        return self.config["agent"]["type"]

    def csv(self, nombre):
        if nombre not in self._cache:
            ruta = self.dir / nombre
            self._cache[nombre] = pd.read_csv(ruta) if ruta.exists() else None
        return self._cache[nombre]

    def semillas(self):
        t = self.csv("train.csv")
        return sorted(t["seed"].unique()) if t is not None and "seed" in t else []


def cargar(carpetas):
    ejecuciones = [Ejecucion(c) for c in carpetas]
    # Si un experimento aparece varias veces, se distingue por la fecha
    nombres = [e.experimento for e in ejecuciones]
    for e in ejecuciones:
        if nombres.count(e.experimento) > 1:
            e.etiqueta = f"{e.experimento} ({e.fecha})"
    return ejecuciones


def azar_baseline():
    """Éxito del agente aleatorio (última ejecución de maze_random_test.py) en train y test."""
    archivos = sorted(Path("results").glob("random_maze/*/summary.json"))
    if not archivos:
        return None
    s = json.loads(archivos[-1].read_text(encoding="utf-8"))
    return {"train": s["train"]["success_rate"]["mean"], "test": s["test"]["success_rate"]["mean"]}


def tasa_eval(ej, split, politica, columna="success"):
    """Valor medio de la evaluación por semilla (array). politica: 'voraz' o 'azar'.

    PPO guarda 'policy' (greedy = la acción más probable, sample = sortear con π);
    DQN guarda 'epsilon' (0 = voraz, 0,05 = con azar); las primeras ejecuciones de DQN, ninguna (solo voraz).
    """
    e = ej.csv("eval.csv")
    if e is None:
        return np.array([])
    e = e[e["split"] == split]
    if "policy" in e.columns:
        e = e[e["policy"] == ("greedy" if politica == "voraz" else "sample")]
    elif "epsilon" in e.columns:
        e = e[np.isclose(e["epsilon"], 0.0 if politica == "voraz" else 0.05)]
    elif politica == "azar":
        return np.array([])
    if columna != "success":
        e = e[e["success"] == 1]
    return e.groupby("seed")[columna].mean().values


def guardar(fig, salida):
    salida = Path(salida)
    salida.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(salida, dpi=200)
    plt.close(fig)


# ----------------------------------------------------------------------------- curva de aprendizaje
METRICAS = {
    "exito": ("success", "Éxito en entrenamiento"),
    "pasos": ("steps", "Pasos por episodio"),
    "recompensa": ("reward", "Recompensa por episodio"),
    "entropia": ("entropy", "Entropía de la política"),
}


def tramos(train, edges, columna):
    """Media de una columna por tramos de pasos, como binned() de plot_memoria.py.
    Devuelve una serie indexada por el número de tramo (solo tramos con datos)."""
    idx = np.digitize(train["step"], edges)
    g = train.groupby(idx)[columna].mean()
    return g[(g.index >= 1) & (g.index < len(edges))]


def grafica_curva(ejecuciones, args):
    columna, nombre_y = METRICAS[args.metrica]
    archivo = "updates.csv" if args.metrica == "entropia" else "train.csv"

    datos = []
    for ej in ejecuciones:
        df = ej.csv(archivo)
        if df is None or columna not in df.columns or df.empty:
            avisar(f"{ej.etiqueta}: no tiene {archivo}" + (" (la entropía solo la guarda PPO)" if args.metrica == "entropia" else ""))
            continue
        datos.append((ej, df))
    if not datos:
        fallar("Ninguna de las ejecuciones elegidas tiene datos para esta métrica.")

    paso_max = max(df["step"].max() for _, df in datos)
    if args.eje == "log":
        # Como en la memoria: desde 1e5 pasos en entrenamientos largos, porque al principio PPO
        # solo registra los episodios cortos (con queso) de su primer rollout
        inicio = 1e5 if paso_max >= 2e6 else paso_max / 50
        paso_min = max(inicio, min(df["step"].min() for _, df in datos))
        edges = np.logspace(np.log10(paso_min), np.log10(paso_max * 1.0001), args.puntos + 1)
        centros = np.sqrt(edges[:-1] * edges[1:])           # centro geométrico (eje logarítmico)
    else:
        edges = np.linspace(0, paso_max * 1.0001, args.puntos + 1)
        centros = (edges[:-1] + edges[1:]) / 2

    fig, ax = plt.subplots(figsize=(6.3, 3.1))
    for i, (ej, df) in enumerate(datos):
        color = COLORES[i % len(COLORES)]
        semillas = sorted(df["seed"].unique()) if "seed" in df.columns else [None]
        curvas = []
        for s in semillas:
            parte = df if s is None else df[df["seed"] == s]
            curvas.append(tramos(parte, edges, columna))
        tabla = pd.concat(curvas, axis=1).dropna()           # solo los tramos con datos en todas las semillas
        if tabla.empty:
            avisar(f"{ej.etiqueta}: sin datos en el rango de pasos")
            continue
        x = centros[tabla.index.values - 1]
        etiqueta = ej.etiqueta + (f" · {len(semillas)} semillas" if len(semillas) > 1 else "")
        if len(semillas) > 1:
            ax.fill_between(x, tabla.min(axis=1), tabla.max(axis=1), color=color, alpha=0.15, lw=0)
        ax.plot(x, tabla.mean(axis=1), color=color, label=etiqueta)

    base = azar_baseline() if args.aleatorio and args.metrica == "exito" else None
    if base:
        ax.axhline(base["train"], color=TEXT2, lw=0.8, ls=":", label=f"Aleatorio ({base['train']:.0%})")
    if args.metrica == "entropia":
        ax.axhline(np.log(4), color=TEXT2, lw=0.8, ls=":", label="Máximo con 4 acciones (ln 4)")

    if args.eje == "log":
        ax.set_xscale("log")
        ax.set_xlabel("Pasos de entorno (escala logarítmica)")
    else:
        ax.set_xlabel("Pasos de entorno")
        ax.xaxis.set_major_formatter(matplotlib.ticker.FuncFormatter(
            lambda v, _: "0" if v == 0 else (f"{v / 1e6:g} M" if v >= 1e6 else f"{v / 1e3:g} k")))
    if args.metrica == "exito":
        ax.set_ylim(0, 1.02)
        ax.yaxis.set_major_formatter(PCT)
    ax.set_ylabel(nombre_y)
    ax.set_title(args.titulo or f"Curva de aprendizaje · {nombre_y.lower()}", loc="left")
    ax.legend(loc="upper center", bbox_to_anchor=(0.5, -0.22), ncol=2)
    guardar(fig, args.salida)


# ----------------------------------------------------------------------------- generalización
def grafica_generalizacion(ejecuciones, args):
    filas = []
    for ej in ejecuciones:
        train = tasa_eval(ej, "train", args.politica)
        test = tasa_eval(ej, "test", args.politica)
        if len(train) == 0 and len(test) == 0:
            avisar(f"{ej.etiqueta}: no tiene evaluación con la política elegida")
            continue
        filas.append((ej.etiqueta, train, test))
    if not filas:
        fallar("Ninguna de las ejecuciones elegidas tiene evaluación con esa política.")

    x = np.arange(len(filas))
    w = 0.36
    fig, ax = plt.subplots(figsize=(max(4.4, 1.15 * len(filas) + 1.6), 3.1))
    for k, (nombre, color, off) in enumerate([("Niveles de entrenamiento", C1, -w / 2 - 0.01),
                                              ("Laberintos nuevos", C2, w / 2 + 0.01)]):
        valores = [f[1 + k] for f in filas]
        medias = [v.mean() if len(v) else np.nan for v in valores]
        stds = [v.std() if len(v) > 1 else np.nan for v in valores]
        barras = ax.bar(x + off, medias, w, color=color, label=nombre, yerr=stds, capsize=2,
                        error_kw={"elinewidth": 0.8, "ecolor": TEXT2})
        for b, m in zip(barras, medias):
            if not np.isnan(m):
                ax.text(b.get_x() + b.get_width() / 2, m + 0.065, f"{m:.0%}", ha="center",
                        va="bottom", fontsize=7, color=TEXT)

    base = azar_baseline() if args.aleatorio else None
    if base:
        ax.axhline(base["test"], color=TEXT2, lw=0.8, ls=":", label=f"Aleatorio en laberintos nuevos ({base['test']:.0%})")
    ax.set_xticks(x, [textwrap.fill(f[0].replace("_", " "), 14) for f in filas])
    ax.set_ylim(0, 1.12)
    ax.yaxis.set_major_formatter(PCT)
    pol = "voraz" if args.politica == "voraz" else "con azar"
    ax.set_ylabel(f"Éxito ({pol})")
    ax.set_title(args.titulo or "Niveles de entrenamiento frente a laberintos nuevos", loc="left")
    ax.legend(loc="upper center", bbox_to_anchor=(0.5, -0.25), ncol=2)
    ax.grid(axis="x", visible=False)
    guardar(fig, args.salida)


# ----------------------------------------------------------------------------- barrido
def grafica_barrido(ejecuciones, args):
    con_barrido = [ej for ej in ejecuciones if ej.csv("sweep.csv") is not None]
    if not con_barrido:
        fallar("Ninguna de las ejecuciones elegidas es un barrido (no tienen sweep.csv).")
    ej = con_barrido[0]
    if len(con_barrido) > 1:
        avisar(f"Solo se dibuja un barrido a la vez: {ej.etiqueta}")

    s = ej.csv("sweep.csv")
    params = list(ej.config.get("sweep", {}).keys())
    metricas = [("success_eval", "a) Éxito en la evaluación"),
                ("success_mean_train", "b) Éxito medio durante el entrenamiento")]

    if len(params) == 2:
        fila, col = params
        fig, axes = plt.subplots(1, 2, figsize=(6.3, 2.9))
        for ax, (m, titulo) in zip(axes, metricas):
            tab = s.pivot_table(index=fila, columns=col, values=m).sort_index(ascending=False)
            im = ax.imshow(tab.values, cmap=SEQ, vmin=0, vmax=1, aspect="auto")
            for i in range(tab.shape[0]):
                for j in range(tab.shape[1]):
                    v = tab.values[i, j]
                    ax.text(j, i, f"{v:.0%}", ha="center", va="center", fontsize=7.5,
                            color="white" if v > 0.62 else TEXT)
            ax.set_xticks(range(tab.shape[1]), [f"{c:g}" for c in tab.columns])
            ax.set_yticks(range(tab.shape[0]), [f"{r:g}" for r in tab.index] if ax is axes[0] else [])
            ax.set_xlabel(col)
            if ax is axes[0]:
                ax.set_ylabel(fila)
            ax.set_title(titulo, loc="left")
            ax.grid(False)
            for sp in ax.spines.values():
                sp.set_visible(False)
        fig.subplots_adjust(top=0.80, wspace=0.12)
        fig.colorbar(im, ax=axes, fraction=0.025, pad=0.02, format=PCT)
    elif len(params) == 1:
        p = params[0]
        fig, ax = plt.subplots(figsize=(6.3, 2.9))
        for (m, titulo), color in zip(metricas, (C1, C2)):
            g = s.groupby(p)[m].mean()
            ax.plot(g.index, g.values, "o-", color=color, label=titulo[3:])
        ax.set_xscale("log")
        ax.set_xlabel(p)
        ax.set_ylim(0, 1.02)
        ax.yaxis.set_major_formatter(PCT)
        ax.legend()
    else:
        fallar(f"{ej.etiqueta}: solo se dibujan barridos de uno o dos hiperparámetros.")

    semillas = sorted(s["seed"].unique()) if "seed" in s.columns else []
    texto_semillas = f"semilla {semillas[0]}" if len(semillas) == 1 else f"{len(semillas)} semillas (media)"
    fig.suptitle(args.titulo or f"Barrido · {ej.experimento} · {texto_semillas}", x=0.01, y=0.98, ha="left", fontsize=9.5)
    guardar(fig, args.salida)


# ----------------------------------------------------------------------------- tabla
def formato(v):
    if len(v) == 0:
        return "-"
    return f"{100 * v.mean():.0f} %" if len(v) == 1 else f"{100 * v.mean():.0f} ± {100 * v.std():.0f} %"


def tabla(ejecuciones):
    filas = []
    for ej in ejecuciones:
        c = ej.config
        p = c["agent"]["params"]
        niveles = c.get("train", {}).get("levels", {}).get("num_levels")
        algoritmo = {"dqn": "Double DQN" if p.get("double_dqn") else "DQN", "ppo": "PPO"}.get(ej.algoritmo, ej.algoritmo)
        pasos = c.get("train", {}).get("total_steps")
        filas.append({
            "ejecucion": ej.etiqueta,
            "algoritmo": algoritmo,
            "red": p.get("network", "impala" if ej.algoritmo == "ppo" else "nature"),
            "niveles": "ilimitados" if niveles == 0 else str(niveles),
            "pasos": f"{pasos:,}".replace(",", ".") if isinstance(pasos, int) else "-",
            "semillas": str(len(ej.semillas())) if ej.semillas() else "-",
            "trainVoraz": formato(tasa_eval(ej, "train", "voraz")),
            "trainAzar": formato(tasa_eval(ej, "train", "azar")),
            "testVoraz": formato(tasa_eval(ej, "test", "voraz")),
            "testAzar": formato(tasa_eval(ej, "test", "azar")),
        })
    return filas


# ----------------------------------------------------------------------------- main
def main():
    parser = argparse.ArgumentParser(description="Gráficas de resultados para la aplicación WPF")
    parser.add_argument("--tipo", choices=["curva", "generalizacion", "barrido", "tabla"], required=True)
    parser.add_argument("--runs", nargs="+", required=True, help="carpetas results/<experimento>/<fecha>")
    parser.add_argument("--salida", help="imagen de salida (.png o .pdf)")
    parser.add_argument("--metrica", choices=list(METRICAS), default="exito")
    parser.add_argument("--eje", choices=["log", "lineal"], default="log")
    parser.add_argument("--puntos", type=int, default=22, help="tramos de la curva")
    parser.add_argument("--politica", choices=["voraz", "azar"], default="azar")
    parser.add_argument("--aleatorio", action="store_true", help="dibujar la línea del agente aleatorio")
    parser.add_argument("--titulo", default="")
    args = parser.parse_args()

    ejecuciones = cargar(args.runs)

    if args.tipo == "tabla":
        print(json.dumps({"filas": tabla(ejecuciones), "avisos": AVISOS}, ensure_ascii=False))
        return

    if not args.salida:
        fallar("Falta --salida")
    {"curva": grafica_curva, "generalizacion": grafica_generalizacion,
     "barrido": grafica_barrido}[args.tipo](ejecuciones, args)
    print(json.dumps({"avisos": AVISOS}, ensure_ascii=False))


if __name__ == "__main__":
    main()
