using System;
using System.Windows.Input;

namespace Aplicacion_WPF.Core
{
    /// <summary>
    /// Comando genérico para enlazar botones de la vista con métodos del ViewModel.
    /// </summary>
    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _ejecutar;
        private readonly Func<object?, bool>? _puedeEjecutar;

        public RelayCommand(Action<object?> ejecutar, Func<object?, bool>? puedeEjecutar = null)
        {
            _ejecutar = ejecutar ?? throw new ArgumentNullException(nameof(ejecutar));
            _puedeEjecutar = puedeEjecutar;
        }

        // WPF vuelve a consultar CanExecute automáticamente cuando cambia el foco, se escribe, etc.
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parametro) => _puedeEjecutar?.Invoke(parametro) ?? true;

        public void Execute(object? parametro) => _ejecutar(parametro);
    }
}
