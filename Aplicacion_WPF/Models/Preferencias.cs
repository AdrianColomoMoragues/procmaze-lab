using System;
using System.IO;
using System.Text.Json;

namespace Aplicacion_WPF.Models
{
    /// <summary>
    /// Opciones de las pantallas que se recuerdan entre sesiones: se leen al abrir la app y se guardan al cerrarla.
    /// Archivo: %AppData%\ProcMaze Lab\preferencias.json (no se borra al recompilar, a diferencia de bin\).
    /// Las rutas de Python y del proyecto no van aquí, sino en config.json (ver ConfiguracionBackend y Ajustes).
    /// Un valor null significa «no guardado»: la pantalla usa su valor por defecto.
    /// </summary>
    public class Preferencias
    {
        public bool Sonido { get; set; } = true;
        public PreferenciasJugar Jugar { get; set; } = new();
        public PreferenciasTest Test { get; set; } = new();
        public PreferenciasResultados Resultados { get; set; } = new();
        public PreferenciasEntrenar Entrenar { get; set; } = new();

        public static string CarpetaDatos =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProcMaze Lab");

        public static string RutaArchivo => Path.Combine(CarpetaDatos, "preferencias.json");

        private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

        public static Preferencias Cargar()
        {
            try
            {
                if (File.Exists(RutaArchivo))
                    return JsonSerializer.Deserialize<Preferencias>(File.ReadAllText(RutaArchivo)) ?? new Preferencias();
            }
            catch (Exception)
            {
                // Archivo dañado o de otra versión: se empieza con los valores por defecto
            }
            return new Preferencias();
        }

        public void Guardar()
        {
            try
            {
                Directory.CreateDirectory(CarpetaDatos);
                File.WriteAllText(RutaArchivo, JsonSerializer.Serialize(this, Opciones));
            }
            catch (Exception)
            {
                // No es grave: la próxima vez se usan los valores por defecto
            }
        }
    }

    public class PreferenciasJugar
    {
        public string? Juego { get; set; }
        public string? Dificultad { get; set; }
        public bool? NivelFijo { get; set; }
        public int? Semilla { get; set; }
    }

    public class PreferenciasTest
    {
        public string? Juego { get; set; }
        public string? Modelo { get; set; }          // ruta del .pt
        public string? Niveles { get; set; }         // train, test o nivel
        public int? Semilla { get; set; }
        public string? Politica { get; set; }
        public int? Episodios { get; set; }
        public int? Fps { get; set; }
        public bool? Pensamiento { get; set; }
        public bool? Red { get; set; }
        public bool? Valor { get; set; }
        public bool? Seguridad { get; set; }
        public bool? Frenar { get; set; }
        public bool? Historial { get; set; }
        public bool? GrabarGif { get; set; }
        public string? CarpetaGrabaciones { get; set; }
    }

    public class PreferenciasResultados
    {
        public string? Tipo { get; set; }
        public string? Filtro { get; set; }
        public string? Metrica { get; set; }
        public string? Eje { get; set; }
        public int? Puntos { get; set; }
        public string? Politica { get; set; }
        public bool? Aleatorio { get; set; }
    }

    public class PreferenciasEntrenar
    {
        public string? Metodo { get; set; }
        public string? Juego { get; set; }
        public string? Dificultad { get; set; }
        public int? NivelInicial { get; set; }
        public int? NumNiveles { get; set; }
        public long? Pasos { get; set; }
        public int? Entornos { get; set; }
        public int? Semillas { get; set; }
        public int? SemillaInicial { get; set; }
        public int? EpisodiosEvaluacion { get; set; }
    }
}
