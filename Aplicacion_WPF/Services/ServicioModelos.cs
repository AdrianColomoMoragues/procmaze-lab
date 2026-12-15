using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    public class ServicioModelos : IServicioModelos
    {
        private readonly ConfiguracionBackend _config;

        public ServicioModelos(ConfiguracionBackend config)
        {
            _config = config;
        }

        public string CarpetaResultados => Path.Combine(_config.CarpetaProyecto, "results");

        public IReadOnlyList<ModeloEntrenado> Buscar()
        {
            if (!Directory.Exists(CarpetaResultados))
                return Array.Empty<ModeloEntrenado>();

            return Directory.EnumerateFiles(CarpetaResultados, "*.pt", SearchOption.AllDirectories)
                .Where(ruta => string.Equals(Path.GetFileName(Path.GetDirectoryName(ruta)), "models",
                                             StringComparison.OrdinalIgnoreCase))
                .Select(ModeloEntrenado.DesdeArchivo)
                .OfType<ModeloEntrenado>()
                .OrderBy(m => m.Experimento)
                .ThenByDescending(m => m.RutaModelo)   // la ejecución más reciente primero
                .ToList();
        }
    }
}
