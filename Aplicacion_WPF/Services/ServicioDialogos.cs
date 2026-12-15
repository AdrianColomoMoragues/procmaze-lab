using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Aplicacion_WPF.Services
{
    public class ServicioDialogos : IServicioDialogos
    {
        public string? SeleccionarArchivo(string titulo, string filtro)
        {
            var dialogo = new OpenFileDialog
            {
                Title = titulo,
                Filter = filtro
            };

            return dialogo.ShowDialog() == true ? dialogo.FileName : null;
        }

        public string? GuardarArchivo(string titulo, string filtro, string nombrePorDefecto)
        {
            var dialogo = new SaveFileDialog
            {
                Title = titulo,
                Filter = filtro,
                FileName = nombrePorDefecto,
                OverwritePrompt = true
            };

            return dialogo.ShowDialog() == true ? dialogo.FileName : null;
        }

        public string? SeleccionarCarpeta(string titulo, string carpetaInicial)
        {
            var dialogo = new OpenFolderDialog { Title = titulo };
            if (Directory.Exists(carpetaInicial))
                dialogo.InitialDirectory = carpetaInicial;

            return dialogo.ShowDialog() == true ? dialogo.FolderName : null;
        }

        public void AbrirCarpeta(string ruta)
        {
            Directory.CreateDirectory(ruta);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ruta}\"") { UseShellExecute = true });
        }
    }
}
