"""
Backend de la pantalla "Jugar" de la aplicación WPF.

Ejecuta un juego de Procgen sin ventana propia: recibe las teclas pulsadas por stdin
y envía cada imagen del juego por stdout para que WPF la dibuje (protocolo en protocolo.py).

Uso (lo lanza WPF):
    python -u procgen_juego.py --env-name maze --distribution-mode easy [--level-seed 7] [--fps 15]

Se basa en el modo interactivo de Procgen (procgen/interactive.py): mismo entorno
ProcgenGym3Env con render_mode="rgb_array", misma traducción de teclas a acciones
(keys_to_act) y misma velocidad (15 pasos por segundo, valor por defecto de gym3.Interactive).
"""

import argparse
import time

from procgen import ProcgenGym3Env

from protocolo import Ordenes, enviar_evento, enviar_imagen


def crear_entorno(args) -> ProcgenGym3Env:
    kwargs = {}
    if args.level_seed is not None:
        # Igual que procgen.interactive: un único nivel fijo
        kwargs["start_level"] = args.level_seed
        kwargs["num_levels"] = 1
    return ProcgenGym3Env(
        num=1,
        env_name=args.env_name,
        distribution_mode=args.distribution_mode,
        render_mode="rgb_array",  # añade info["rgb"] = imagen de 512x512 para personas
        **kwargs,
    )


def main():
    parser = argparse.ArgumentParser(description="Juego de Procgen controlado desde WPF")
    parser.add_argument("--env-name", default="maze")
    parser.add_argument("--distribution-mode", default="easy")
    parser.add_argument("--level-seed", type=int, default=None)
    parser.add_argument("--fps", type=int, default=15)
    args = parser.parse_args()

    env = crear_entorno(args)
    ordenes = Ordenes()

    enviar_evento(tipo="listo", juego=args.env_name, dificultad=args.distribution_mode)
    enviar_imagen(env.get_info()[0]["rgb"])

    periodo = 1.0 / args.fps
    episodio, retorno, pasos = 1, 0.0, 0

    while not ordenes.salir:
        inicio = time.perf_counter()

        # La combinación más larga de teclas pulsadas; sin teclas = acción "no hacer nada"
        accion = env.keys_to_act([ordenes.teclas])[0]
        env.act(accion)

        recompensa, _, primero = env.observe()
        retorno += float(recompensa[0])
        pasos += 1

        info = env.get_info()[0]

        # first = True: el paso anterior terminó el episodio y Procgen ya ha empezado uno nuevo.
        # prev_level_complete = 1 si se superó el nivel (si no, se acabó el tiempo o se murió)
        if primero[0]:
            exito = bool(info.get("prev_level_complete", 0))
            enviar_evento(tipo="episodio", n=episodio, recompensa=retorno, pasos=pasos, exito=exito)
            episodio, retorno, pasos = episodio + 1, 0.0, 0

        enviar_evento(tipo="paso", episodio=episodio, pasos=pasos, recompensa=retorno)
        enviar_imagen(info["rgb"])

        espera = periodo - (time.perf_counter() - inicio)
        if espera > 0:
            time.sleep(espera)


if __name__ == "__main__":
    try:
        main()
    except (BrokenPipeError, KeyboardInterrupt):
        # WPF ha cerrado la conexión: salir sin traceback
        pass
