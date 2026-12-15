using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Aplicacion_WPF.Models
{
    /// <summary>
    /// Una ejecución del proyecto de Python: una carpeta results/&lt;experimento&gt;/&lt;fecha&gt;/
    /// con su config.json y los CSV que haya guardado (train, eval, updates, sweep).
    /// </summary>
    public class Ejecucion
    {
        public string Carpeta { get; init; } = string.Empty;
        public string Experimento { get; init; } = string.Empty;
        public string Fecha { get; init; } = string.Empty;
        public string Algoritmo { get; init; } = string.Empty;   // "dqn" o "ppo"
        public string Red { get; init; } = string.Empty;
        public bool DoubleDqn { get; init; }
        public int NivelesEntrenamiento { get; init; }
        public int NumSemillas { get; init; }
        public string ParametrosBarrido { get; init; } = string.Empty;

        public bool TieneEntrenamiento { get; init; }   // train.csv
        public bool TieneEvaluacion { get; init; }      // eval.csv
        public bool TieneActualizaciones { get; init; } // updates.csv (PPO: entropía, pérdidas)
        public bool EsBarrido { get; init; }            // sweep.csv

        public string NombreAlgoritmo => Algoritmo switch
        {
            "dqn" => DoubleDqn ? "Double DQN" : "DQN",
            "ppo" => "PPO",
            _ => Algoritmo.ToUpperInvariant()
        };

        public string Nombre => $"{Experimento} · {Fecha}";

        public string Descripcion => EsBarrido
            ? $"Barrido de {NombreAlgoritmo} · {ParametrosBarrido}"
            : $"{NombreAlgoritmo} · {Red} · " +
              (NivelesEntrenamiento == 0 ? "niveles ilimitados" : $"{NivelesEntrenamiento} niveles") +
              (NumSemillas > 1 ? $" · {NumSemillas} semillas" : "");

        /// <summary>Lee el config.json de la carpeta; null si no es una ejecución de DQN o PPO.</summary>
        public static Ejecucion? DesdeCarpeta(string carpeta)
        {
            try
            {
                var rutaConfig = Path.Combine(carpeta, "config.json");
                if (!File.Exists(rutaConfig))
                    return null;

                using var documento = JsonDocument.Parse(File.ReadAllText(rutaConfig));
                var config = documento.RootElement.GetProperty("config");
                var agente = config.GetProperty("agent");
                string algoritmo = agente.GetProperty("type").GetString() ?? "";
                if (algoritmo != "dqn" && algoritmo != "ppo")
                    return null;   // el agente aleatorio no se compara aquí

                var parametros = agente.TryGetProperty("params", out var p) ? p : default;
                var directorio = new DirectoryInfo(carpeta);

                return new Ejecucion
                {
                    Carpeta = directorio.FullName,
                    Experimento = directorio.Parent?.Name ?? "",
                    Fecha = FormatearFecha(directorio.Name),
                    Algoritmo = algoritmo,
                    Red = Texto(parametros, "network") ?? (algoritmo == "ppo" ? "impala" : "nature"),
                    DoubleDqn = parametros.ValueKind == JsonValueKind.Object &&
                                parametros.TryGetProperty("double_dqn", out var dd) && dd.ValueKind == JsonValueKind.True,
                    NivelesEntrenamiento = Niveles(config),
                    NumSemillas = config.TryGetProperty("seeds", out var s) && s.ValueKind == JsonValueKind.Array ? s.GetArrayLength() : 1,
                    ParametrosBarrido = config.TryGetProperty("sweep", out var sw) && sw.ValueKind == JsonValueKind.Object
                        ? string.Join(" × ", sw.EnumerateObject().Select(x => x.Name))
                        : "",
                    TieneEntrenamiento = File.Exists(Path.Combine(carpeta, "train.csv")),
                    TieneEvaluacion = File.Exists(Path.Combine(carpeta, "eval.csv")),
                    TieneActualizaciones = File.Exists(Path.Combine(carpeta, "updates.csv")),
                    EsBarrido = File.Exists(Path.Combine(carpeta, "sweep.csv")),
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string? Texto(JsonElement elemento, string clave) =>
            elemento.ValueKind == JsonValueKind.Object &&
            elemento.TryGetProperty(clave, out var valor) && valor.ValueKind == JsonValueKind.String
                ? valor.GetString()
                : null;

        private static int Niveles(JsonElement config) =>
            config.TryGetProperty("train", out var train) &&
            train.TryGetProperty("levels", out var levels) &&
            levels.TryGetProperty("num_levels", out var num) &&
            num.TryGetInt32(out var n)
                ? n
                : 0;

        /// <summary>"20261211-063704" -> "11/12/2026 06:37".</summary>
        private static string FormatearFecha(string carpeta) =>
            DateTime.TryParseExact(carpeta, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
                                   DateTimeStyles.None, out var fecha)
                ? fecha.ToString("dd/MM/yyyy HH:mm")
                : carpeta;
    }

    /// <summary>Una fila de la tabla resumen (la devuelve Backend/graficas.py --tipo tabla).</summary>
    public class FilaResumen
    {
        public string Ejecucion { get; set; } = "";
        public string Algoritmo { get; set; } = "";
        public string Red { get; set; } = "";
        public string Niveles { get; set; } = "";
        public string Pasos { get; set; } = "";
        public string Semillas { get; set; } = "";
        public string TrainVoraz { get; set; } = "";
        public string TrainAzar { get; set; } = "";
        public string TestVoraz { get; set; } = "";
        public string TestAzar { get; set; } = "";
    }
}
