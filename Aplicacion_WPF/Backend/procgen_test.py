"""
Backend de la pantalla "Test" de la aplicación WPF.

Carga un agente entrenado (DQN o PPO) del proyecto proyecto-rl-procgen y lo pone a jugar,
enviando cada imagen a WPF (protocolo en protocolo.py). Hace lo mismo que maze_dqn_test.py
y maze_ppo_test.py, pero sin ventana propia.

Uso (lo lanza WPF, con la carpeta del proyecto como directorio de trabajo):
    python -u procgen_test.py --modelo results/<exp>/<fecha>/models/dqn_seed0.pt
                              [--niveles train|test] [--episodios 10] [--fps 10]
                              [--politica voraz|epsilon|sortear|probable] [--epsilon 0.05] [--nivel 7]
                              [--grabar CARPETA]

Con --grabar se guardan en CARPETA un GIF con todos los episodios, un GIF por episodio e info.json
(ver grabador_gif.py).

El modelo se interpreta con el config.json de su ejecución (carpeta padre de models/):
tipo de agente, hiperparámetros (red nature/impala...), entorno y niveles de evaluación.
"""

import argparse
import json
import os
import re
import sys
import time
import warnings
from pathlib import Path

warnings.filterwarnings("ignore")  # avisos del gym antiguo

# Los módulos del proyecto (envs, agents) se importan desde el directorio de trabajo
sys.path.insert(0, os.getcwd())

import gymnasium as gym  # noqa: E402
import numpy as np  # noqa: E402
import torch  # noqa: E402

import envs  # noqa: E402,F401  (registra Procgen-v0)
from protocolo import Ordenes, enviar_evento, enviar_imagen  # noqa: E402


def leer_config(modelo: Path) -> dict:
    run_dir = modelo.parents[1]   # results/<exp>/<fecha>/models/x.pt -> results/<exp>/<fecha>
    return json.loads((run_dir / "config.json").read_text(encoding="utf-8"))["config"]


def semilla_del_modelo(modelo: Path) -> int:
    """dqn_seed3.pt -> 3 (la semilla con la que se entrenó)."""
    m = re.search(r"seed(\d+)", modelo.stem)
    return int(m.group(1)) if m else 0


# Nombres de las acciones para el panel "lo que piensa el agente".
# moves: las 4 del wrapper (MOVE_ACTIONS = ↑ → ↓ ←); full: las 15 de Procgen (get_combos en procgen/env.py)
NOMBRES_MOVES = ["↑", "→", "↓", "←"]
NOMBRES_FULL = ["↙", "←", "↖", "↓", "·", "↑", "↘", "→", "↗", "D", "A", "W", "S", "Q", "E"]


def nombres_acciones(n):
    if n == len(NOMBRES_MOVES):
        return NOMBRES_MOVES
    if n == len(NOMBRES_FULL):
        return NOMBRES_FULL
    return [str(i) for i in range(n)]


UMBRAL_DUDA = 0.1          # margen entre la mejor acción y la segunda por debajo del cual "duda"
PAUSA_DUDA = 0.7           # segundos de pausa en las dudas si se activa "frenar"


def confianza(tipo_valores, valores):
    """Seguridad de la decisión, de 0 a 1, y si el agente "duda".

    PPO (probabilidades): 1 - entropía normalizada de π (1 = segura del todo, 0 = todas igual de probables).
    DQN (valores Q): diferencia entre el mejor Q y el segundo, relativa al rango de los Q.
    Duda: la mejor y la segunda están a menos de UMBRAL_DUDA (en probabilidad o en Q relativo).
    """
    v = np.asarray(valores, dtype=float)
    orden = np.sort(v)[::-1]
    if tipo_valores == "prob":
        p = np.clip(v, 1e-12, 1.0)
        entropia = float(-(p * np.log(p)).sum())
        seguridad = 1.0 - entropia / np.log(len(v))
        margen = orden[0] - orden[1]
    else:
        rango = orden[0] - orden[-1]
        margen = (orden[0] - orden[1]) / rango if rango > 1e-9 else 0.0
        seguridad = margen
    return float(np.clip(seguridad, 0, 1)), bool(margen < UMBRAL_DUDA)


def a_imagen(estado):
    """Observación (3, 64, 64) canales primero -> imagen (64, 64, 3) para enviarla."""
    return np.transpose(np.asarray(estado, dtype=np.uint8), (1, 2, 0))


def crear_agente(config, environment, semilla, politica, epsilon):
    """Devuelve (agente, función estado -> (acción, decisión)).

    La función elige la acción exactamente igual que act() del agente, pero además devuelve
    lo que ha "pensado" para enviarlo a WPF:
      DQN: los valores Q(s, a) de q_net y si la acción ha sido al azar (ε).
      PPO: las probabilidades π(a|s) de policy_net y el valor V(s) de value_net.
    """
    tipo = config["agent"]["type"]
    params = {**config["agent"]["params"], "seed": semilla}

    if tipo == "dqn":
        from agents.dqn_agent import DQNAgent
        agente = DQNAgent(environment=environment, params=params)
        eps = epsilon if politica == "epsilon" else 0.0

        @torch.no_grad()
        def elegir(estado):
            # Mismo orden que DQNAgent.act: primero se sortea la exploración con su rng
            al_azar = agente.rng.random() < eps
            estado_t = torch.as_tensor(estado, device=agente.device).unsqueeze(0)   # (1, 3, 64, 64)
            q = agente.q_net(estado_t)[0].cpu().numpy()                            # (4,)
            if al_azar:
                accion = int(agente.rng.integers(agente.action_size))
            else:
                accion = int(q.argmax())
            return accion, {"tipoValores": "q", "valores": q.tolist(), "azar": bool(al_azar)}

        return agente, elegir

    if tipo == "ppo":
        from agents.ppo_agent import PPOAgent
        agente = PPOAgent(environment=environment, params=params)
        deterministic = politica == "probable"

        @torch.no_grad()
        def elegir(estado):
            estado_t = torch.as_tensor(estado, device=agente.device).unsqueeze(0)
            distribucion = agente.policy_net.distribution(estado_t)     # Categorical(logits)
            probs = distribucion.probs[0]
            valor = float(agente.value_net(estado_t)[0])               # V(s) del crítico
            # Como PPOAgent.act: la más probable o sortear con π
            accion = int(probs.argmax().item()) if deterministic else int(distribucion.sample().item())
            return accion, {"tipoValores": "prob", "valores": probs.cpu().tolist(), "valor": valor, "azar": False}

        return agente, elegir

    raise ValueError(f"Tipo de agente no soportado: {tipo}")


def main():
    parser = argparse.ArgumentParser(description="Ver jugar a un agente entrenado desde WPF")
    parser.add_argument("--modelo", required=True, help="archivo .pt dentro de results/<exp>/<fecha>/models/")
    parser.add_argument("--niveles", choices=["train", "test"], default="train")
    parser.add_argument("--nivel", type=int, default=None,
                        help="jugar siempre este nivel (semilla de Procgen); tiene prioridad sobre --niveles")
    parser.add_argument("--episodios", type=int, default=10)
    parser.add_argument("--fps", type=int, default=10, help="pasos por segundo (0 = lo más rápido posible)")
    parser.add_argument("--politica", choices=["voraz", "epsilon", "sortear", "probable"], default="voraz")
    parser.add_argument("--epsilon", type=float, default=0.05)
    parser.add_argument("--grabar", default=None, help="carpeta donde guardar los GIF del test")
    args = parser.parse_args()

    modelo = Path(args.modelo)
    config = leer_config(modelo)
    semilla = semilla_del_modelo(modelo)
    if args.nivel is not None:
        niveles = {"start_level": args.nivel, "num_levels": 1}   # un único nivel fijo
    else:
        niveles = config["eval"][f"{args.niveles}_levels"]

    environment = gym.make("Procgen-v0", **config["env"], **niveles, render_mode="rgb_array")
    agente, elegir_accion = crear_agente(config, environment, semilla, args.politica, args.epsilon)
    agente.read_model(modelo)

    ordenes = Ordenes()
    enviar_evento(tipo="listo",
                  algoritmo=config["agent"]["type"],
                  red=config["agent"]["params"].get("network", "nature"),
                  dispositivo=str(agente.device),
                  acciones=nombres_acciones(environment.action_space.n))

    periodo = 1.0 / args.fps if args.fps > 0 else 0.0
    resultados = []

    grabador = None
    if args.grabar:
        from grabador_gif import GrabadorGif
        grabador = GrabadorGif(args.grabar, args.episodios)

    for episodio in range(args.episodios):
        # Como DQNAgent.test: la semilla solo en el primer reset, el resto sigue la secuencia
        estado, info = environment.reset(seed=semilla if episodio == 0 else None)
        nivel = info["level_seed"]
        imagen = environment.render()
        enviar_imagen(imagen)
        if grabador:
            grabador.nuevo_episodio(episodio + 1, nivel)
            grabador.fotograma(imagen, 0, 0.0)
        enviar_imagen(a_imagen(estado), b"O")
        retorno = 0.0

        while not ordenes.salir:
            inicio = time.perf_counter()
            # La decisión se envía antes del paso: explica la imagen que se está viendo
            accion, decision = elegir_accion(estado)
            seguridad, duda = confianza(decision["tipoValores"], decision["valores"])
            enviar_evento(tipo="decision", accion=accion, confianza=seguridad, duda=duda, **decision)
            estado_anterior = np.array(estado, copy=True)   # copia: el entorno puede reutilizar el mismo array
            estado, recompensa, terminated, truncated, info = environment.step(accion)
            retorno += recompensa
            if terminated or truncated:
                # No se dibuja: Procgen ya ha generado el nivel siguiente
                break
            # Si la imagen no cambia, la acción no ha movido nada (en maze: chocar contra una pared)
            choque = bool(np.array_equal(estado_anterior, estado))
            enviar_evento(tipo="paso", episodio=episodio + 1, pasos=info["steps"], recompensa=retorno, choque=choque)
            imagen = environment.render()
            enviar_imagen(imagen)
            enviar_imagen(a_imagen(estado), b"O")
            if grabador:
                grabador.fotograma(imagen, info["steps"], retorno)
            if duda and ordenes.opcion("frenar") == "1":
                time.sleep(PAUSA_DUDA)
            espera = periodo - (time.perf_counter() - inicio)
            if espera > 0:
                time.sleep(espera)

        if ordenes.salir:
            if grabador:   # el episodio a medias también se guarda, marcado como detenido
                guardar_gif(grabador, None, info.get("steps", 0), retorno)
            break

        if grabador:
            guardar_gif(grabador, bool(terminated), info["steps"], retorno)
        resultados.append({"exito": bool(terminated), "pasos": info["steps"]})
        enviar_evento(tipo="episodio", n=episodio + 1, nivel=nivel, recompensa=retorno,
                      pasos=info["steps"], exito=bool(terminated))
        time.sleep(0.3)   # una pausa corta para ver el final del episodio

    exitos = [r for r in resultados if r["exito"]]

    # Primero los GIF: si WPF ya ha dejado de leer (test detenido), los avisos fallarían
    ruta_general = None
    if grabador:
        avisar(tipo="gif", general=True, ruta="")   # empieza a guardar el GIF general (tarda unos segundos)
        try:
            ruta_general = grabador.terminar({
                "modelo": str(modelo), "algoritmo": config["agent"]["type"],
                "niveles": "nivel" if args.nivel is not None else args.niveles, "nivel": args.nivel,
                "politica": args.politica, "episodios_pedidos": args.episodios,
                "exitos": len(exitos), "episodios_jugados": len(resultados),
            })
        except Exception as error:   # noqa: BLE001
            print(f"No se pudo guardar el GIF general: {error}", file=sys.stderr, flush=True)

    avisar(tipo="resumen",
           episodios=len(resultados),
           exitos=len(exitos),
           pasosMedios=(sum(r["pasos"] for r in resultados) / len(resultados)) if resultados else 0.0,
           pasosMediosExito=(sum(r["pasos"] for r in exitos) / len(exitos)) if exitos else 0.0)
    if grabador:
        avisar(tipo="gif", general=True, ruta=str(ruta_general) if ruta_general else "")
    environment.close()


def avisar(**evento):
    """enviar_evento que no falla si WPF ya ha cerrado la conexión."""
    try:
        enviar_evento(**evento)
    except (BrokenPipeError, OSError, ValueError):
        pass


def guardar_gif(grabador, exito, pasos, recompensa):
    """Guarda el GIF del episodio y avisa a WPF; un fallo al grabar no debe parar el test."""
    try:
        ruta = grabador.fin_episodio(exito, pasos, recompensa)
        if ruta:
            avisar(tipo="gif", general=False, ruta=str(ruta))
    except Exception as error:   # noqa: BLE001
        print(f"No se pudo guardar el GIF del episodio: {error}", file=sys.stderr, flush=True)


if __name__ == "__main__":
    try:
        main()
    except (BrokenPipeError, KeyboardInterrupt):
        pass
