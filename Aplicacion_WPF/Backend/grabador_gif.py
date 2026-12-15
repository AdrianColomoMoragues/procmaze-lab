"""
Grabación en GIF de un test (opción «Grabar GIF» de Test → Ver jugar).

Por cada test se crea una carpeta con la fecha y la hora (la elige WPF) con:
    todos_los_episodios.gif              todos los episodios seguidos
    episodio_01_nivel_4821_llega.gif     un GIF por episodio
    info.json                            modelo, opciones y resultados del test

Cada fotograma lleva en la esquina superior derecha un recuadro con el episodio, el nivel,
el paso y la recompensa. Al acabar cada episodio se muestra el resultado durante un momento.

Para que los archivos no pesen demasiado, los fotogramas se reducen a 256×256 y se guarda
uno de cada dos pasos. Los GIF se reproducen a la velocidad real de Procgen (15 pasos/s),
sea cual sea la velocidad elegida en la app.
"""

import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

LADO = 256                    # tamaño de los fotogramas del GIF
CADA = 2                      # se guarda un fotograma de cada CADA pasos
PASOS_POR_SEGUNDO = 15        # velocidad de Procgen en modo interactivo
MS_FOTOGRAMA = int(round(1000 * CADA / PASOS_POR_SEGUNDO / 10)) * 10   # los GIF van en centésimas: 130 ms
MS_RESULTADO = 1200           # duración del cartel de fin de episodio
COLORES = 128                 # colores por fotograma (paleta del GIF)

AMARILLO = (255, 255, 85)     # mismos colores que la app (Tema/Estilos.xaml)
VERDE = (85, 255, 85)
ROJO = (255, 85, 85)
GRIS = (168, 168, 168)
BLANCO = (255, 255, 255)

# Constantes de Pillow con nombre nuevo (≥ 9.1) y antiguo
_LANCZOS = getattr(getattr(Image, "Resampling", Image), "LANCZOS")
_OCTREE = getattr(getattr(Image, "Quantize", Image), "FASTOCTREE", 2)
_SIN_TRAMA = getattr(getattr(Image, "Dither", Image), "NONE", 0)


def _fuente(tamano):
    """DejaVu Sans Mono en negrita, que viene con matplotlib (ya instalado); si no, la de Pillow."""
    try:
        from matplotlib import font_manager
        ruta = font_manager.findfont("DejaVu Sans Mono:bold", fallback_to_default=True)
        return ImageFont.truetype(ruta, tamano)
    except Exception:
        try:
            return ImageFont.load_default(size=tamano)
        except TypeError:          # Pillow < 10.1
            return ImageFont.load_default()


class GrabadorGif:
    def __init__(self, carpeta, total_episodios):
        self.carpeta = Path(carpeta)
        self.carpeta.mkdir(parents=True, exist_ok=True)
        self.total = total_episodios
        self.fuente = _fuente(11)
        self.fuente_cartel = _fuente(17)
        self.todos = []           # (fotograma, ms) de todos los episodios, para el GIF general
        self.episodio = []        # (fotograma, ms) del episodio en curso
        self.ultimo = None        # último fotograma sin rótulos, para el cartel final
        self.n = 0
        self.nivel = 0
        self.paso = 0
        self.recompensa = 0.0
        self.resultados = []

    # ---------- Durante el test ----------

    def nuevo_episodio(self, n, nivel):
        self.n, self.nivel = n, nivel
        self.episodio = []
        self.paso, self.recompensa = 0, 0.0

    def fotograma(self, rgb, paso, recompensa):
        """Imagen del juego tras el paso indicado; solo se guarda una de cada CADA."""
        self.paso, self.recompensa = paso, recompensa
        if paso % CADA != 0:
            return
        imagen = Image.fromarray(np.asarray(rgb, dtype=np.uint8)).convert("RGB").resize((LADO, LADO), _LANCZOS)
        self.ultimo = imagen
        self.episodio.append((self._paleta(self._rotulo(imagen)), MS_FOTOGRAMA))

    def fin_episodio(self, exito, pasos, recompensa):
        """exito: True (llega), False (tiempo agotado) o None (test detenido). Devuelve la ruta del GIF."""
        if self.ultimo is None:
            return None
        self.paso, self.recompensa = pasos, recompensa
        cartel = self._cartel(self._rotulo(self.ultimo.copy()), exito)
        self.episodio.append((self._paleta(cartel), MS_RESULTADO))

        final = {True: "llega", False: "tiempo_agotado", None: "detenido"}[exito]
        ruta = self.carpeta / f"episodio_{self.n:02d}_nivel_{self.nivel}_{final}.gif"
        self._guardar(ruta, self.episodio)
        self.todos.extend(self.episodio)
        self.resultados.append({"episodio": self.n, "nivel": int(self.nivel), "pasos": int(pasos),
                                "recompensa": float(recompensa), "resultado": final, "gif": ruta.name})
        self.episodio = []
        self.ultimo = None
        return ruta

    def terminar(self, info):
        """Guarda el GIF con todos los episodios e info.json. Devuelve la ruta del GIF general."""
        ruta = None
        if self.todos:
            ruta = self.carpeta / "todos_los_episodios.gif"
            self._guardar(ruta, self.todos)
        info = {**info, "episodios": self.resultados,
                "gif": {"lado": LADO, "cada_pasos": CADA, "ms_fotograma": MS_FOTOGRAMA}}
        (self.carpeta / "info.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
        return ruta

    # ---------- Dibujo ----------

    def _rotulo(self, imagen):
        """Recuadro semitransparente arriba a la derecha con la información del episodio."""
        lineas = [(f"EPISODIO {self.n}/{self.total}", AMARILLO),
                  (f"NIVEL {self.nivel}", BLANCO),
                  (f"PASO {self.paso}", BLANCO),
                  (f"RECOMPENSA {self.recompensa:g}", BLANCO)]
        capa = Image.new("RGBA", imagen.size, (0, 0, 0, 0))
        dibujo = ImageDraw.Draw(capa)
        alto_linea = 13
        ancho = max(dibujo.textlength(texto, font=self.fuente) for texto, _ in lineas)
        x1, y0 = LADO - 4, 4
        x0, y1 = x1 - ancho - 12, y0 + alto_linea * len(lineas) + 8
        dibujo.rectangle([x0, y0, x1, y1], fill=(0, 0, 0, 170), outline=(0, 0, 0, 255), width=1)
        for i, (texto, color) in enumerate(lineas):
            dibujo.text((x0 + 6, y0 + 4 + i * alto_linea), texto, font=self.fuente, fill=color + (255,))
        return Image.alpha_composite(imagen.convert("RGBA"), capa).convert("RGB")

    def _cartel(self, imagen, exito):
        """Franja central con el resultado del episodio."""
        texto, color = {True: ("✓ NIVEL SUPERADO", VERDE),
                        False: ("✗ TIEMPO AGOTADO", ROJO),
                        None: ("■ TEST DETENIDO", GRIS)}[exito]
        capa = Image.new("RGBA", imagen.size, (0, 0, 0, 0))
        dibujo = ImageDraw.Draw(capa)
        y = LADO // 2
        dibujo.rectangle([0, y - 20, LADO, y + 20], fill=(0, 0, 0, 190))
        ancho = dibujo.textlength(texto, font=self.fuente_cartel)
        dibujo.text(((LADO - ancho) / 2 + 2, y - 9), texto, font=self.fuente_cartel, fill=(0, 0, 0, 255))  # sombra
        dibujo.text(((LADO - ancho) / 2, y - 11), texto, font=self.fuente_cartel, fill=color + (255,))
        return Image.alpha_composite(imagen.convert("RGBA"), capa).convert("RGB")

    @staticmethod
    def _paleta(imagen):
        """A colores indexados ya, para que la memoria no crezca demasiado con muchos episodios."""
        return imagen.quantize(colors=COLORES, method=_OCTREE, dither=_SIN_TRAMA)

    @staticmethod
    def _guardar(ruta, fotogramas):
        imagenes = [f for f, _ in fotogramas]
        imagenes[0].save(ruta, save_all=True, append_images=imagenes[1:],
                         duration=[ms for _, ms in fotogramas], loop=0, optimize=False, disposal=1)
