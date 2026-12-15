using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aplicacion_WPF.Models
{
    /// <summary>Opción de un desplegable: Id es lo que se pasa a Python, Nombre lo que ve el usuario.</summary>
    public record Opcion(string Id, string Nombre);

    /// <summary>
    /// Un modelo entrenado del proyecto de Python: results/&lt;experimento&gt;/&lt;fecha&gt;/models/&lt;algoritmo&gt;_seed&lt;n&gt;.pt
    /// La información se lee del config.json de su ejecución (results/&lt;experimento&gt;/&lt;fecha&gt;/config.json).
    /// </summary>
    public class ModeloEntrenado
    {
        public string RutaModelo { get; init; } = string.Empty;
        public string Experimento { get; init; } = string.Empty;
        public string Fecha { get; init; } = string.Empty;
        public int Semilla { get; init; }
        /// <summary>Valor del barrido en el nombre del archivo (ppo_learning_rate0.001_seed0.pt → "learning_rate0.001").</summary>
        public string Variante { get; init; } = string.Empty;
        public string Algoritmo { get; init; } = string.Empty;   // "dqn" o "ppo" (agent.type)
        public string Red { get; init; } = string.Empty;         // "nature" o "impala"
        public bool DoubleDqn { get; init; }
        public string Juego { get; init; } = string.Empty;       // env.env_name, p. ej. "maze"
        public string Dificultad { get; init; } = string.Empty;
        public int NivelesEntrenamiento { get; init; }           // train.levels.num_levels (0 = ilimitados)

        public string NombreAlgoritmo => Algoritmo switch
        {
            "dqn" => DoubleDqn ? "Double DQN" : "DQN",
            "ppo" => "PPO",
            _ => Algoritmo.ToUpperInvariant()
        };

        /// <summary>Texto del desplegable.</summary>
        public string Nombre => Variante.Length > 0
            ? $"{Experimento} · {Fecha} · {Variante} · semilla {Semilla}"
            : $"{Experimento} · {Fecha} · semilla {Semilla}";

        public string Descripcion =>
            $"{NombreAlgoritmo} con red {Red}, entrenado en " +
            (NivelesEntrenamiento == 0 ? "niveles ilimitados" : $"{NivelesEntrenamiento} niveles") +
            $" ({Dificultad}).";

        /// <summary>
        /// Crea el modelo a partir de su .pt leyendo el config.json de la ejecución.
        /// Devuelve null si el archivo no tiene esa estructura.
        /// </summary>
        public static ModeloEntrenado? DesdeArchivo(string rutaModelo)
        {
            try
            {
                var carpetaModels = Directory.GetParent(rutaModelo);              // .../models
                var carpetaEjecucion = carpetaModels?.Parent;                      // .../<fecha>
                var carpetaExperimento = carpetaEjecucion?.Parent;                 // .../<experimento>
                if (carpetaEjecucion is null || carpetaExperimento is null)
                    return null;

                var rutaConfig = Path.Combine(carpetaEjecucion.FullName, "config.json");
                if (!File.Exists(rutaConfig))
                    return null;

                using var documento = JsonDocument.Parse(File.ReadAllText(rutaConfig));
                var config = documento.RootElement.GetProperty("config");
                var agente = config.GetProperty("agent");
                var parametros = agente.GetProperty("params");
                var entorno = config.GetProperty("env");

                string algoritmo = agente.GetProperty("type").GetString() ?? "";
                var nombreArchivo = Path.GetFileNameWithoutExtension(rutaModelo);
                var semilla = Regex.Match(nombreArchivo, @"seed(\d+)");
                var variante = Regex.Match(nombreArchivo, @"^[a-z]+_(.+)_seed\d+$");

                return new ModeloEntrenado
                {
                    RutaModelo = rutaModelo,
                    Experimento = carpetaExperimento.Name,
                    Fecha = FormatearFecha(carpetaEjecucion.Name),
                    Semilla = semilla.Success ? int.Parse(semilla.Groups[1].Value) : 0,
                    Variante = variante.Success ? variante.Groups[1].Value : string.Empty,
                    Algoritmo = algoritmo,
                    // Valores por defecto de DQNAgent ("nature") y PPOAgent ("impala")
                    Red = Texto(parametros, "network") ?? (algoritmo == "ppo" ? "impala" : "nature"),
                    DoubleDqn = parametros.TryGetProperty("double_dqn", out var dd) && dd.ValueKind == JsonValueKind.True,
                    Juego = Texto(entorno, "env_name") ?? "maze",
                    Dificultad = Texto(entorno, "distribution_mode") ?? "easy",
                    NivelesEntrenamiento = NivelesDeEntrenamiento(config),
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string? Texto(JsonElement elemento, string clave) =>
            elemento.TryGetProperty(clave, out var valor) && valor.ValueKind == JsonValueKind.String
                ? valor.GetString()
                : null;

        private static int NivelesDeEntrenamiento(JsonElement config)
        {
            if (config.TryGetProperty("train", out var train) &&
                train.TryGetProperty("levels", out var levels) &&
                levels.TryGetProperty("num_levels", out var num) &&
                num.TryGetInt32(out var n))
                return n;
            return 0;
        }

        /// <summary>"20261211-063704" -> "11/12/2026 06:37".</summary>
        private static string FormatearFecha(string carpeta) =>
            DateTime.TryParseExact(carpeta, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                                   DateTimeStyles.None, out var fecha)
                ? fecha.ToString("dd/MM/yyyy HH:mm")
                : carpeta;
    }
}
