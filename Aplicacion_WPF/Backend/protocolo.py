"""
Protocolo de comunicación entre los scripts del backend y la aplicación WPF.

stdin (texto, una orden por línea):
    teclas LEFT UP      -> teclas pulsadas ahora mismo (solo en procgen_juego.py)
    opcion frenar 1     -> cambia una opción mientras se ejecuta (solo en procgen_test.py)
    salir               -> termina el proceso

stdout (binario): mensajes con cabecera de 5 bytes = tipo (1 byte) + longitud (uint32 little-endian)
    b"F" imagen : ancho (uint16) + alto (uint16) + píxeles RGB (alto x ancho x 3 bytes)
    b"O" imagen de 64x64 que recibe la red (mismo formato que "F")
    b"E" evento : JSON en UTF-8, p. ej. {"tipo": "episodio", "n": 1, "recompensa": 10.0, "pasos": 54}

stderr: avisos y errores (WPF muestra la última línea si el proceso falla).
"""

import json
import struct
import sys
import threading

import numpy as np

# Teclas que entiende Procgen (ver get_combos en procgen/env.py)
TECLAS_VALIDAS = {"LEFT", "RIGHT", "UP", "DOWN", "Q", "W", "E", "A", "S", "D"}


class Ordenes:
    """Lee las órdenes de WPF por stdin en un hilo aparte.

    teclas: conjunto de teclas pulsadas ahora mismo.
    salir:  True cuando WPF pide salir o cierra la tubería.
    """

    def __init__(self):
        self.lock = threading.Lock()
        self._teclas = set()
        self.salir = False
        self._opciones = {}
        threading.Thread(target=self._leer, daemon=True).start()

    def opcion(self, clave, por_defecto=None):
        with self.lock:
            return self._opciones.get(clave, por_defecto)

    @property
    def teclas(self):
        with self.lock:
            return list(self._teclas)

    def _leer(self):
        for linea in sys.stdin:
            partes = linea.split()
            if not partes:
                continue
            if partes[0] == "salir":
                break
            if partes[0] == "teclas":
                with self.lock:
                    self._teclas = {t for t in partes[1:] if t in TECLAS_VALIDAS}
            elif partes[0] == "opcion" and len(partes) == 3:
                with self.lock:
                    self._opciones[partes[1]] = partes[2]
        self.salir = True


def _enviar(tipo: bytes, datos: bytes):
    salida = sys.stdout.buffer
    salida.write(struct.pack("<cI", tipo, len(datos)))
    salida.write(datos)
    salida.flush()


def enviar_imagen(rgb: np.ndarray, tipo: bytes = b"F"):
    alto, ancho, _ = rgb.shape
    _enviar(tipo, struct.pack("<HH", ancho, alto) + np.ascontiguousarray(rgb, dtype=np.uint8).tobytes())


def enviar_evento(**datos):
    _enviar(b"E", json.dumps(datos).encode("utf-8"))
