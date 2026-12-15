"""
Entrenamiento lanzado desde la app (Entrenar → Configurar → Entrenar).

Hace lo mismo que maze_dqn_train.py y maze_ppo_train.py del proyecto, con sus agentes y sus
utilidades (no se modifica nada del proyecto), y guarda igual en results/<experimento>/<fecha-hora>/:
    config.json, train.csv, updates.csv (PPO), eval.csv, summary.json y models/*.pt
así que Test y Resultados ven estos entrenamientos como cualquier otro.

Lo que añade para la app:
  - progreso en directo (pasos, velocidad, tiempo restante, éxito de los últimos 100 episodios...);
  - detener: guarda el modelo tal como esté y lo marca en summary.json ("detenido": true);
  - continuar un modelo (train.init_model) también con DQN;
  - barrido de UN hiperparámetro (sweep: {clave: [valores]}): sweep.csv como maze_ppo_sweep.py.

Uso (lo lanza WPF, con la carpeta del proyecto como directorio de trabajo):
    python entrenar.py --config <config.json generado por la app>

stdout: eventos del protocolo (protocolo.py). Lo que imprimen los agentes se descarta para no
mezclarse con los eventos. stdin: "salir" para detener.

Eventos:
    inicio      carpeta, algoritmo, dispositivo, pasosTotales, entrenamientos
    fase        texto, indice, total                     (qué entrenamiento o evaluación va)
    progreso    pasosHechos, pasosEntrenamiento, pasosGlobal, pasosGlobalTotal, velocidad, restanteS,
                episodios, exito100, recompensa100, epsilon, perdida, entropia
    evaluacion  semilla, conjunto, politica, tasaExito, pasosMedios
    fin         carpeta, detenido, tiempoS, resumen
"""

import argparse
import csv
import json
import math
import os
import sys
import time
import warnings
from pathlib import Path

warnings.filterwarnings("ignore")   # avisos del gym antiguo

# Canal de eventos: el stdout real. Después, sys.stdout se redirige a la nada para que los
# print de los agentes (con \r) no se mezclen con los mensajes binarios.
_SALIDA = sys.stdout.buffer
sys.stdout = open(os.devnull, "w", encoding="utf-8")

import struct  # noqa: E402

from protocolo import Ordenes  # noqa: E402

# El proyecto (directorio de trabajo) tiene envs/, agents/ y utils/
sys.path.insert(0, os.getcwd())

INTERVALO_PROGRESO = 1.0   # segundos entre eventos de progreso


# ----------------------------------------------------------------------------- eventos
def _limpiar(valor):
    """JSON válido para C#: NaN e infinito pasan a null; numpy a tipos de Python."""
    if isinstance(valor, dict):
        return {k: _limpiar(v) for k, v in valor.items()}
    if isinstance(valor, (list, tuple)):
        return [_limpiar(v) for v in valor]
    if hasattr(valor, "item"):            # escalares de numpy
        valor = valor.item()
    if isinstance(valor, float) and (math.isnan(valor) or math.isinf(valor)):
        return None
    return valor


def evento(**datos):
    try:
        cuerpo = json.dumps(_limpiar(datos), ensure_ascii=False).encode("utf-8")
        _SALIDA.write(struct.pack("<cI", b"E", len(cuerpo)))
        _SALIDA.write(cuerpo)
        _SALIDA.flush()
    except (BrokenPipeError, OSError, ValueError):
        pass   # WPF ya no escucha (p. ej. se ha cerrado la app): se sigue y se guarda igual


def log(texto):
    """Línea para el registro de la pestaña En marcha."""
    evento(tipo="registro", texto=texto)


# ----------------------------------------------------------------------------- vigilancia
class Detenido(Exception):
    """WPF ha pedido detener el entrenamiento."""


class Avance:
    """Cuenta los pasos de todos los entrenamientos y manda el progreso cada segundo."""

    def __init__(self, total_global):
        self.total_global = total_global
        self.hechos_antes = 0          # pasos de los entrenamientos ya terminados
        self.pasos = 0                 # pasos del entrenamiento actual
        self.total = 1
        self.inicio = time.time()
        self.ultimo_envio = 0.0

    def nuevo_entrenamiento(self, total):
        self.hechos_antes += self.pasos
        self.pasos, self.total = 0, total
        self.inicio = time.time()
        self.ultimo_envio = self.inicio   # el primer aviso, al segundo: antes la velocidad no es fiable

    def contar(self, agente, n):
        self.pasos += n
        ahora = time.time()
        if ahora - self.ultimo_envio >= INTERVALO_PROGRESO:
            self.ultimo_envio = ahora
            self.enviar(agente, ahora)

    def enviar(self, agente, ahora=None):
        ahora = ahora or time.time()
        velocidad = self.pasos / max(ahora - self.inicio, 1e-6)
        global_hechos = self.hechos_antes + self.pasos
        restante = (self.total_global - global_hechos) / velocidad if velocidad > 0 else None

        resultados = getattr(agente, "results", []) or []
        recientes = resultados[-100:]
        exito = sum(r["success"] for r in recientes) / len(recientes) if recientes else None
        recompensa = sum(r["reward"] for r in recientes) / len(recientes) if recientes else None

        epsilon = perdida = entropia = None
        if resultados and "epsilon" in resultados[-1]:          # DQN
            epsilon = resultados[-1].get("epsilon")
            perdida = resultados[-1].get("loss")
        actualizaciones = getattr(agente, "updates", None)       # PPO
        if actualizaciones:
            ultima = actualizaciones[-1]
            entropia = ultima.get("entropy")
            perdida = ultima.get("policy_loss", ultima.get("actor_loss"))

        evento(tipo="progreso", pasosHechos=self.pasos, pasosEntrenamiento=self.total,
               pasosGlobal=global_hechos, pasosGlobalTotal=self.total_global,
               velocidad=velocidad, restanteS=restante, episodios=len(resultados),
               exito100=exito, recompensa100=recompensa,
               epsilon=epsilon, perdida=perdida, entropia=entropia)


class Vigilante:
    """Envuelve el entorno: cuenta los pasos para el progreso y corta si WPF pide detener.

    El resto de atributos (action_space, num_envs...) pasan tal cual al entorno real,
    así que los agentes del proyecto lo usan sin saber que está envuelto.
    """

    def __init__(self, entorno, ordenes, avance=None):
        self._entorno = entorno
        self._ordenes = ordenes
        self._avance = avance
        self._n = getattr(entorno, "num_envs", 1)
        self.agente = None

    def __getattr__(self, nombre):
        return getattr(self._entorno, nombre)

    def reset(self, *args, **kwargs):
        return self._entorno.reset(*args, **kwargs)

    def step(self, accion):
        if self._ordenes.salir:
            raise Detenido()
        salida = self._entorno.step(accion)
        if self._avance is not None:
            self._avance.contar(self.agente, self._n)
        return salida

    def close(self):
        return self._entorno.close()


# ----------------------------------------------------------------------------- utilidades
def append_row(path, row):
    """Añade una fila a un CSV (con cabecera si es nuevo), como en maze_ppo_sweep.py."""
    nuevo = not path.exists()
    with open(path, "a", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(row.keys()))
        if nuevo:
            writer.writeheader()
        writer.writerow(row)


def politicas_eval(config):
    """[(clave en summary.json, nombre legible, kwargs de agent.test)] según el algoritmo."""
    if config["agent"]["type"] == "dqn":
        lista = []
        for eps in config["eval"].get("epsilons", [0.0]):
            sufijo = "" if eps == 0 else f"_eps{eps}"
            lista.append((sufijo, "voraz" if eps == 0 else f"ε = {eps}", {"epsilon": eps}))
        return lista
    lista = []
    for politica in config["eval"].get("policies", ["sample"]):
        sufijo = "" if politica == "sample" else f"_{politica}"
        lista.append((sufijo, "sortear con π" if politica == "sample" else "más probable",
                      {"deterministic": politica == "greedy"}))
    return lista


class Entrenador:
    def __init__(self, config, ordenes):
        import gymnasium as gym
        import envs  # noqa: F401  (registra Procgen-v0)
        self.gym = gym
        self.config = config
        self.ordenes = ordenes
        self.algoritmo = config["agent"]["type"]
        if self.algoritmo == "dqn":
            from agents.dqn_agent import DQNAgent
            self.Agente = DQNAgent
        elif self.algoritmo == "ppo":
            from agents.ppo_agent import PPOAgent
            self.Agente = PPOAgent
        else:
            raise ValueError(f"Algoritmo no soportado: {self.algoritmo}")

    def entorno_entrenamiento(self):
        c = self.config
        if self.algoritmo == "dqn":
            return self.gym.make("Procgen-v0", **c["env"], **c["train"]["levels"])
        from envs.procgen_vec_env import ProcgenVecEnv
        return ProcgenVecEnv(num_envs=c["train"]["num_envs"], step_penalty=c["train"].get("step_penalty", 0.0),
                             **c["env"], **c["train"]["levels"])

    def entrenar(self, params, semilla, ruta_modelo, avance):
        """Entrena una semilla. Devuelve (agente, resultados, detenido). El modelo se guarda siempre."""
        entorno = Vigilante(self.entorno_entrenamiento(), self.ordenes, avance)
        agente = self.Agente(environment=entorno, params={**params, "seed": semilla})
        entorno.agente = agente
        log(f"Semilla {semilla} · dispositivo {agente.device}")

        modelo_inicial = self.config["train"].get("init_model")
        if modelo_inicial:
            ruta = modelo_inicial.format(seed=semilla)
            agente.read_model(ruta)
            log(f"Pesos iniciales de {ruta}")

        detenido = False
        try:
            resultados = agente.train(total_steps=self.config["train"]["total_steps"])
        except Detenido:
            resultados = list(getattr(agente, "results", []))
            detenido = True
            log("Detenido: se guarda el modelo tal como está")
        finally:
            entorno.close()
        avance.enviar(agente)
        agente.save_model(ruta_modelo)
        log(f"Modelo guardado: {ruta_modelo.name}")
        return agente, resultados, detenido

    def evaluar(self, agente, semilla, niveles, kwargs):
        """agent.test en un conjunto de niveles. Lanza Detenido si se pide parar."""
        agente.env = Vigilante(self.gym.make("Procgen-v0", **self.config["env"], **niveles), self.ordenes)
        try:
            return agente.test(total_episodes=self.config["eval"]["episodes"], seed=semilla, **kwargs)
        finally:
            agente.env.close()


# ----------------------------------------------------------------------------- entrenamiento normal
def entrenamiento_normal(config, ordenes, run_dir, avance):
    import numpy as np
    from utils.evaluation import summarize, summarize_seeds
    from utils.results import CSVLogger

    e = Entrenador(config, ordenes)
    semillas = config["seeds"]
    conjuntos = {"train": config["eval"]["train_levels"], "test": config["eval"]["test_levels"]}
    eval_por_semilla, train_por_semilla = {}, []
    detenido = False

    with CSVLogger(run_dir / "train.csv") as train_log, CSVLogger(run_dir / "eval.csv") as eval_log:
        updates_log = CSVLogger(run_dir / "updates.csv") if e.algoritmo == "ppo" else None
        try:
            for i, semilla in enumerate(semillas, start=1):
                evento(tipo="fase", texto=f"Entrenando semilla {semilla} ({i}/{len(semillas)})",
                       indice=i, total=len(semillas))
                avance.nuevo_entrenamiento(config["train"]["total_steps"])
                agente, resultados, detenido = e.entrenar(
                    config["agent"]["params"], semilla, run_dir / "models" / f"{e.algoritmo}_seed{semilla}.pt", avance)

                for r in resultados:
                    train_log.write({"seed": semilla, **r})
                if updates_log is not None:
                    for fila in getattr(agente, "updates", []):
                        updates_log.write({"seed": semilla, **fila})
                if resultados:
                    ultimos = resultados[-max(1, len(resultados) // 10):]
                    train_por_semilla.append({"episodes": len(resultados),
                                              "final_success_rate": float(np.mean([r["success"] for r in ultimos]))})
                if detenido:
                    break

                # Evaluación en los niveles de entrenamiento y en niveles nuevos
                for sufijo, nombre, kwargs in politicas_eval(config):
                    for conjunto, niveles in conjuntos.items():
                        evento(tipo="fase", texto=f"Evaluando semilla {semilla} · {conjunto} · {nombre}",
                               indice=i, total=len(semillas))
                        try:
                            res = e.evaluar(agente, semilla, niveles, kwargs)
                        except Detenido:
                            detenido = True
                            break
                        for r in res:
                            fila = {"split": conjunto, **({"epsilon": kwargs["epsilon"]} if "epsilon" in kwargs
                                                         else {"policy": "greedy" if kwargs["deterministic"] else "sample"}),
                                    "seed": semilla, **r}
                            eval_log.write(fila)
                        resumen = summarize(res)
                        eval_por_semilla.setdefault(conjunto + sufijo, []).append(resumen)
                        evento(tipo="evaluacion", semilla=semilla, conjunto=conjunto, politica=nombre,
                               tasaExito=resumen["success_rate"], pasosMedios=resumen["mean_steps"])
                        log(f"Evaluación semilla {semilla} · {conjunto} · {nombre}: "
                            f"éxito {resumen['success_rate']:.0%}, {resumen['mean_steps']:.0f} pasos")
                    if detenido:
                        break
                if detenido:
                    break
        finally:
            if updates_log is not None:
                updates_log.close()

    resumen = {}
    if train_por_semilla:
        resumen["train_final"] = summarize_seeds(train_por_semilla)
    for clave, por_semilla in eval_por_semilla.items():
        resumen[clave] = summarize_seeds(por_semilla)
    return resumen, detenido


# ----------------------------------------------------------------------------- barrido
def barrido(config, ordenes, run_dir, avance):
    """Un entrenamiento por valor (y semilla); evalúa en los niveles de entrenamiento, como maze_ppo_sweep.py."""
    import numpy as np
    from utils.evaluation import summarize

    e = Entrenador(config, ordenes)
    (clave, valores), = config["sweep"].items()
    sufijo, nombre_politica, kwargs = politicas_eval(config)[0]
    combinaciones = [(s, v) for s in config["seeds"] for v in valores]
    detenido = False
    filas = []

    for i, (semilla, valor) in enumerate(combinaciones, start=1):
        evento(tipo="fase", texto=f"Barrido {clave} = {valor:g} · semilla {semilla} ({i}/{len(combinaciones)})",
               indice=i, total=len(combinaciones))
        avance.nuevo_entrenamiento(config["train"]["total_steps"])
        inicio = time.time()
        params = {**config["agent"]["params"], clave: valor}
        modelo = run_dir / "models" / f"{e.algoritmo}_{clave}{valor:g}_seed{semilla}.pt"
        agente, resultados, detenido = e.entrenar(params, semilla, modelo, avance)
        for r in resultados:
            append_row(run_dir / "train.csv", {clave: valor, "seed": semilla, **r})
        if detenido:
            break

        evento(tipo="fase", texto=f"Evaluando {clave} = {valor:g} · semilla {semilla}", indice=i, total=len(combinaciones))
        try:
            res = e.evaluar(agente, semilla, config["eval"]["train_levels"], kwargs)
        except Detenido:
            detenido = True
            break
        r_eval = summarize(res)
        fila = {clave: valor, "seed": semilla,
                "success_eval": r_eval["success_rate"],
                "mean_steps_eval": r_eval["mean_steps"],
                "success_mean_train": float(np.mean([r["success"] for r in resultados])) if resultados else float("nan"),
                "episodes_train": len(resultados),
                "tiempo_s": round(time.time() - inicio, 1)}
        append_row(run_dir / "sweep.csv", fila)
        filas.append(fila)
        evento(tipo="evaluacion", semilla=semilla, conjunto=f"{clave} = {valor:g}", politica=nombre_politica,
               tasaExito=r_eval["success_rate"], pasosMedios=r_eval["mean_steps"])
        log(f"{clave} = {valor:g} · semilla {semilla}: éxito evaluación {r_eval['success_rate']:.0%}, "
            f"éxito medio entrenando {fila['success_mean_train']:.0%}")

    resumen = {"barrido": {clave: valores},
               "combinaciones_hechas": len(filas),
               "mejor": max(filas, key=lambda f: f["success_eval"]) if filas else None}
    return resumen, detenido


# ----------------------------------------------------------------------------- principal
def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--config", required=True, help="config.json generado por la app")
    args = parser.parse_args()

    with open(args.config, encoding="utf-8") as f:
        config = json.load(f)

    from utils.results import make_run_dir, save_config, save_json

    ordenes = Ordenes()
    es_barrido = bool(config.get("sweep"))
    n_valores = len(next(iter(config["sweep"].values()))) if es_barrido else 1
    n_entrenamientos = len(config["seeds"]) * n_valores
    avance = Avance(config["train"]["total_steps"] * n_entrenamientos)

    run_dir = make_run_dir(config["experiment"])
    save_config(run_dir, config)
    (run_dir / "models").mkdir()

    try:
        import torch
        dispositivo = torch.cuda.get_device_name(0) if torch.cuda.is_available() else "cpu"
    except Exception:   # noqa: BLE001
        dispositivo = "desconocido"
    evento(tipo="inicio", carpeta=str(run_dir), algoritmo=config["agent"]["type"], dispositivo=dispositivo,
           pasosTotales=avance.total_global, entrenamientos=n_entrenamientos)
    log(f"Resultados en {run_dir}")

    inicio = time.time()
    if es_barrido:
        resumen, detenido = barrido(config, ordenes, run_dir, avance)
    else:
        resumen, detenido = entrenamiento_normal(config, ordenes, run_dir, avance)

    resumen["tiempo_s"] = round(time.time() - inicio, 1)
    resumen["detenido"] = detenido
    resumen["origen"] = "Aplicacion_WPF"
    save_json(run_dir / "summary.json", resumen)

    log("Entrenamiento detenido" if detenido else "Entrenamiento terminado")
    evento(tipo="fin", carpeta=str(run_dir), detenido=detenido, tiempoS=resumen["tiempo_s"], resumen=resumen)


if __name__ == "__main__":
    try:
        main()
    except Exception:   # el error completo va a stderr; WPF muestra la última línea
        import traceback
        traceback.print_exc(file=sys.stderr)
        sys.stderr.flush()
        sys.exit(1)
