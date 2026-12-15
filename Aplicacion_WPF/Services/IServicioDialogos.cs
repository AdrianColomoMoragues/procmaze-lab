namespace Aplicacion_WPF.Services
{
    /// <summary>
    /// Abstrae los diálogos del sistema para que los ViewModels no dependan de la vista.
    /// </summary>
    public interface IServicioDialogos
    {
        /// <summary>Devuelve la ruta elegida o null si se cancela.</summary>
        string? SeleccionarArchivo(string titulo, string filtro);

        /// <summary>Diálogo de "Guardar como". Devuelve la ruta elegida o null si se cancela.</summary>
        string? GuardarArchivo(string titulo, string filtro, string nombrePorDefecto);

        /// <summary>Diálogo para elegir una carpeta. Devuelve la ruta elegida o null si se cancela.</summary>
        string? SeleccionarCarpeta(string titulo, string carpetaInicial);

        /// <summary>Abre una carpeta en el Explorador de Windows (la crea si no existe).</summary>
        void AbrirCarpeta(string ruta);
    }
}
