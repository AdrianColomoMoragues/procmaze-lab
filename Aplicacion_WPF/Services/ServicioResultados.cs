using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    public class ServicioResultados : IServicioResultados
    {
        private readonly ConfiguracionBackend _config;

        public ServicioResultados(ConfiguracionBackend config)
        {
            _config = config;
        }

        public string CarpetaResultados => Path.Combine(_config.CarpetaProyecto, "results");

        public IReadOnlyList<Ejecucion> Buscar()
        {
            if (!Directory.Exists(CarpetaResultados))
                return Array.Empty<Ejecucion>();

            // results/<experimento>/<fecha>/config.json
            return Directory.EnumerateDirectories(CarpetaResultados)
                .SelectMany(Directory.EnumerateDirectories)
                .Select(Ejecucion.DesdeCarpeta)
                .OfType<Ejecucion>()
                .OrderBy(e => e.Experimento)
                .ThenByDescending(e => e.Carpeta)   // la más reciente primero
                .ToList();
        }
    }
}
