using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Aplicacion_WPF.Core
{
    /// <summary>
    /// Clase base de todos los ViewModels: avisa a la vista cuando cambia una propiedad.
    /// </summary>
    public abstract class ViewModelBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? nombrePropiedad = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nombrePropiedad));
        }

        /// <summary>
        /// Asigna el valor al campo y notifica el cambio solo si el valor es distinto.
        /// </summary>
        protected bool SetProperty<T>(ref T campo, T valor, [CallerMemberName] string? nombrePropiedad = null)
        {
            if (EqualityComparer<T>.Default.Equals(campo, valor))
                return false;

            campo = valor;
            OnPropertyChanged(nombrePropiedad);
            return true;
        }
    }
}
