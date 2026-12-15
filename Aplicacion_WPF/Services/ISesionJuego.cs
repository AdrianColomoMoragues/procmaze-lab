using System;
using System.Collections.Generic;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    /// <summary>
    /// Una partida en curso: el proceso de Python (Backend/procgen_juego.py) que ejecuta el juego.
    /// Los eventos se lanzan desde un hilo en segundo plano, no desde el de la interfaz.
    /// </summary>
    public interface ISesionJuego
    {
        event Action<ImagenJuego>? ImagenRecibida;

        /// <summary>Imagen de 64x64 que recibe la red (solo en Test).</summary>
        event Action<ImagenJuego>? ObservacionRecibida;
        event Action<EventoJuego>? EventoRecibido;
        event Action<ResultadoPython>? Terminada;

        /// <summary>Arranca el proceso. Suscribirse a los eventos antes de llamarlo.</summary>
        void Iniciar();

        /// <summary>Envía las teclas pulsadas en este momento (LEFT, RIGHT, UP, DOWN, Q, W, E, A, S, D).</summary>
        void EnviarTeclas(IEnumerable<string> teclas);

        /// <summary>Cambia una opción mientras se ejecuta (p. ej. "frenar" = "1").</summary>
        void EnviarOpcion(string clave, string valor);

        /// <summary>
        /// Milisegundos que se espera a que termine tras Detener() antes de cerrarlo a la fuerza (2 s por defecto).
        /// Test lo amplía cuando graba un GIF, para que le dé tiempo a guardarlo.
        /// </summary>
        int EsperaAlCerrarMs { get; set; }

        /// <summary>Pide al juego que termine; si no lo hace en EsperaAlCerrarMs, se cierra a la fuerza.</summary>
        void Detener();
    }
}
