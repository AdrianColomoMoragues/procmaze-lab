using System.Collections.Generic;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    /// <summary>Busca las ejecuciones (results/&lt;experimento&gt;/&lt;fecha&gt;/) del proyecto de Python.</summary>
    public interface IServicioResultados
    {
        string CarpetaResultados { get; }

        IReadOnlyList<Ejecucion> Buscar();
    }
}
