using System.Collections.Generic;
using System.Text.Json;

namespace Aplicacion_WPF.Models
{
    /// <summary>Una imagen del juego en RGB (3 bytes por píxel, fila a fila).</summary>
    public record ImagenJuego(byte[] Pixeles, int Ancho, int Alto);

    /// <summary>
    /// Evento enviado por el backend en JSON. Según el tipo se rellenan unos campos u otros:
    ///  - "listo":    el juego o el agente ha arrancado (Algoritmo, Red, Dispositivo en Test).
    ///  - "episodio": ha terminado el episodio N (Recompensa, Pasos; en Test también Nivel y Exito).
    ///  - "resumen":  fin del test (Episodios, Exitos, PasosMedios, PasosMediosExito).
    ///  - "paso":     avance del episodio en curso para el marcador (Episodio, Pasos, Recompensa acumulada).
    ///  - "decision": lo que ha pensado el agente en este paso (Accion, TipoValores, Valores, Valor, Azar).
    ///  - "gif":      grabación de Test (Ruta del GIF guardado; General = el de todos los episodios,
    ///                con Ruta vacía cuando empieza a guardarlo).
    /// </summary>
    public class EventoJuego
    {
        public string Tipo { get; set; } = string.Empty;

        // listo
        public string Algoritmo { get; set; } = string.Empty;
        public string Red { get; set; } = string.Empty;
        public string Dispositivo { get; set; } = string.Empty;
        public List<string>? Acciones { get; set; }          // nombres de las acciones: ↑ → ↓ ←

        // paso
        public int Episodio { get; set; }

        // episodio
        public int N { get; set; }
        public long Nivel { get; set; }
        public double Recompensa { get; set; }
        public int Pasos { get; set; }
        public bool Exito { get; set; }

        // resumen
        public int Episodios { get; set; }
        public int Exitos { get; set; }
        public double PasosMedios { get; set; }
        public double PasosMediosExito { get; set; }

        // decision
        public int Accion { get; set; }
        public string TipoValores { get; set; } = string.Empty;   // "q" (DQN) o "prob" (PPO)
        public List<double>? Valores { get; set; }                // Q(s, a) o π(a|s), una por acción
        public double? Valor { get; set; }                        // V(s) del crítico (solo PPO)
        public bool Azar { get; set; }                            // DQN: acción al azar por ε
        public double Confianza { get; set; }                     // seguridad de la decisión, de 0 a 1
        public bool Duda { get; set; }                            // la mejor y la segunda acción casi empatan

        // paso
        public bool Choque { get; set; }                          // la acción no ha movido nada (pared)

        // gif
        public string Ruta { get; set; } = string.Empty;          // archivo .gif guardado
        public bool General { get; set; }                         // el GIF con todos los episodios

        // ----- Entrenamiento (Backend/entrenar.py) -----

        // inicio y fin
        public string Carpeta { get; set; } = string.Empty;       // results/<experimento>/<fecha>
        public long PasosTotales { get; set; }                    // pasos de todos los entrenamientos
        public int Entrenamientos { get; set; }                   // semillas × valores del barrido

        // fase y registro
        public string Texto { get; set; } = string.Empty;
        public int Indice { get; set; }
        public int Total { get; set; }

        // progreso (cada segundo)
        public long PasosHechos { get; set; }                     // del entrenamiento actual
        public long PasosEntrenamiento { get; set; }              // total del entrenamiento actual
        public long PasosGlobal { get; set; }                     // de todos los entrenamientos
        public long PasosGlobalTotal { get; set; }
        public double Velocidad { get; set; }                     // pasos/s
        public double? RestanteS { get; set; }
        public double? Exito100 { get; set; }                     // éxito en los últimos 100 episodios
        public double? Recompensa100 { get; set; }
        public double? Epsilon { get; set; }                      // DQN
        public double? Perdida { get; set; }
        public double? Entropia { get; set; }                     // PPO

        // evaluacion
        public int Semilla { get; set; }
        public string Conjunto { get; set; } = string.Empty;      // train, test o "learning_rate = 0.001"
        public string Politica { get; set; } = string.Empty;
        public double TasaExito { get; set; }

        // fin
        public bool Detenido { get; set; }
        public double TiempoS { get; set; }
        public JsonElement? Resumen { get; set; }                 // summary.json
    }

    /// <summary>Una fila de la tabla de resultados de Test.</summary>
    public record ResultadoEpisodio(int N, long Nivel, int Pasos, double Recompensa, bool Exito)
    {
        public string ExitoTexto => Exito ? "Llega" : "Tiempo agotado";
    }
}
