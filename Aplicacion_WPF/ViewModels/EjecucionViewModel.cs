using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Una ejecución en la lista de Resultados, con su casilla de selección.</summary>
    public class EjecucionViewModel : ViewModelBase
    {
        public EjecucionViewModel(Ejecucion datos)
        {
            Datos = datos;
        }

        public Ejecucion Datos { get; }

        public string Nombre => Datos.Nombre;
        public string Descripcion => Datos.Descripcion;

        private bool _seleccionada;
        public bool Seleccionada
        {
            get => _seleccionada;
            set => SetProperty(ref _seleccionada, value);
        }
    }
}
