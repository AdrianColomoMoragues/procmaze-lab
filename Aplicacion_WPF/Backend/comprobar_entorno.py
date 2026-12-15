"""
Comprobación del entorno de Python (botón «Comprobar entorno» de Ajustes).

Lo lanza WPF con el python.exe que se quiere comprobar y la carpeta del proyecto como
directorio de trabajo. Escribe en stdout una lista JSON con una línea por comprobación:
    [{"nombre": "PyTorch", "estado": "ok" | "aviso" | "error", "detalle": "2.11.0 · CUDA: RTX 5080"}, ...]

Cada comprobación va en su propio try: si una falla, las demás se hacen igual.
"""

import argparse
import json
import os
import sys
import warnings
from pathlib import Path

warnings.filterwarnings("ignore")

resultados = []


def anotar(nombre, estado, detalle):
    resultados.append({"nombre": nombre, "estado": estado, "detalle": detalle})


def comprobar(nombre, funcion):
    try:
        estado, detalle = funcion()
    except Exception as error:   # noqa: BLE001
        estado, detalle = "error", f"{type(error).__name__}: {error}"
    anotar(nombre, estado, detalle)


def version_python():
    v = sys.version_info
    texto = f"{v.major}.{v.minor}.{v.micro} · {sys.executable}"
    # procgen 0.10.7 solo tiene versiones para Python 3.7–3.10
    return ("ok" if (3, 7) <= (v.major, v.minor) <= (3, 10) else "aviso"), texto


def carpeta_proyecto(proyecto):
    def comprobar_carpeta():
        carpeta = Path(proyecto)
        if not carpeta.is_dir():
            return "error", f"No existe: {carpeta}"
        faltan = [n for n in ("envs", "agents") if not (carpeta / n).is_dir()]
        if faltan:
            return "error", f"Falta {', '.join(faltan)}/ en {carpeta}"
        return "ok", str(carpeta)
    return comprobar_carpeta


def modulo(nombre_import, aviso_si_falta=False):
    def comprobar_modulo():
        try:
            m = __import__(nombre_import)
        except ImportError:
            return ("aviso" if aviso_si_falta else "error"), "No está instalado"
        return "ok", str(getattr(m, "__version__", "instalado")).strip()
    return comprobar_modulo


def procgen_funciona():
    from procgen import ProcgenGym3Env
    env = ProcgenGym3Env(num=1, env_name="maze", start_level=0, num_levels=1)
    _, obs, _ = env.observe()
    forma = obs["rgb"].shape
    env.close()
    return "ok", f"maze arranca · imagen {forma[1]}×{forma[2]}"


def entorno_proyecto():
    sys.path.insert(0, os.getcwd())
    import envs  # noqa: F401  (registra Procgen-v0)
    return "ok", "import envs correcto (Procgen-v0 registrado)"


def pytorch():
    import torch
    if torch.cuda.is_available():
        return "ok", f"{torch.__version__} · GPU: {torch.cuda.get_device_name(0)}"
    return "aviso", f"{torch.__version__} · sin GPU (CUDA no disponible): irá más lento"


def modelos(proyecto):
    def contar():
        carpeta = Path(proyecto) / "results"
        if not carpeta.is_dir():
            return "aviso", f"No hay carpeta results/ en {proyecto}"
        n = sum(1 for p in carpeta.rglob("*.pt") if p.parent.name == "models")
        return ("ok" if n else "aviso"), f"{n} modelos entrenados en results/"
    return contar


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--proyecto", default=os.getcwd())
    args = parser.parse_args()

    # Lo que impriman las librerías al importarse va a stderr, para no estropear el JSON de stdout
    salida = sys.stdout
    sys.stdout = sys.stderr

    comprobar("Python", version_python)
    comprobar("Carpeta del proyecto", carpeta_proyecto(args.proyecto))
    comprobar("NumPy", modulo("numpy"))
    comprobar("Gym", modulo("gym"))
    comprobar("Gymnasium", modulo("gymnasium"))
    comprobar("Procgen", modulo("procgen"))
    comprobar("Procgen funciona", procgen_funciona)
    comprobar("Entorno del proyecto (envs)", entorno_proyecto)
    comprobar("PyTorch", pytorch)
    comprobar("Matplotlib (Resultados)", modulo("matplotlib"))
    comprobar("Pandas (Resultados)", modulo("pandas"))
    comprobar("Pillow (grabar GIF)", modulo("PIL"))
    comprobar("Modelos entrenados", modelos(args.proyecto))

    salida.write(json.dumps(resultados, ensure_ascii=False))
    salida.flush()


if __name__ == "__main__":
    main()
