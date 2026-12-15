using System.Collections.Generic;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    /// <summary>Busca los modelos entrenados del proyecto de Python.</summary>
    public interface IServicioModelos
    {
        /// <summary>Carpeta donde se buscan (results/ del proyecto).</summary>
        string CarpetaResultados { get; }

        /// <summary>Todos los .pt de results/&lt;experimento&gt;/&lt;fecha&gt;/models/ con su config.json.</summary>
        IReadOnlyList<ModeloEntrenado> Buscar();
    }
}
