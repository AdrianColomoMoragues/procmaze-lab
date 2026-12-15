using System;
using System.IO;
using System.Text.Json;

namespace Aplicacion_WPF.Models
{
    /// <summary>
    /// Rutas del entorno de Python. Se guardan en config.json junto al ejecutable
    /// (bin\Debug\net10.0-windows\config.json); si no existe, se crea con los valores por defecto.
    /// </summary>
    public class ConfiguracionBackend
    {
        /// <summary>python.exe del .venv que tiene procgen instalado.</summary>
        public string RutaPython { get; set; } = @"C:\proyectos\proyecto-rl-procgen\.venv\Scripts\python.exe";

        /// <summary>Carpeta del proyecto de Python (directorio de trabajo del proceso).</summary>
        public string CarpetaProyecto { get; set; } = @"C:\proyectos\proyecto-rl-procgen";

        private static string RutaArchivo => Path.Combine(AppContext.BaseDirectory, "config.json");

        private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

        public static ConfiguracionBackend Cargar()
        {
            try
            {
                if (File.Exists(RutaArchivo))
                {
                    var json = File.ReadAllText(RutaArchivo);
                    return JsonSerializer.Deserialize<ConfiguracionBackend>(json) ?? new ConfiguracionBackend();
                }
            }
            catch (Exception)
            {
                // Si el archivo está mal escrito, se usan los valores por defecto
            }

            var porDefecto = new ConfiguracionBackend();
            porDefecto.Guardar();
            return porDefecto;
        }

        public void Guardar()
        {
            try
            {
                File.WriteAllText(RutaArchivo, JsonSerializer.Serialize(this, Opciones));
            }
            catch (Exception)
            {
                // No es grave: la próxima vez se vuelven a usar los valores por defecto
            }
        }
    }
}
