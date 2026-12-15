using System;
using System.Windows;

namespace Aplicacion_WPF.Core
{
    /// <summary>
    /// Los procesos de Python avisan desde hilos en segundo plano, pero las propiedades
    /// enlazadas a la vista solo se pueden cambiar desde el hilo de la interfaz.
    /// </summary>
    public static class HiloInterfaz
    {
        public static void Ejecutar(Action accion)
        {
            Application.Current?.Dispatcher.InvokeAsync(accion);
        }
    }
}
