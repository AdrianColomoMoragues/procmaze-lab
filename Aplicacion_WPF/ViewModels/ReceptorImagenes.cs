using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Convierte las imágenes que llegan de Python en una imagen de WPF.
    /// Lo usan Jugar y Test. Se dibuja siempre la última imagen recibida: si llegan
    /// varias seguidas antes de que la interfaz pueda dibujar, las viejas se descartan.
    /// </summary>
    public class ReceptorImagenes : ViewModelBase
    {
        private WriteableBitmap? _bitmap;
        private ImagenJuego? _pendiente;
        private int _dibujoProgramado;

        private ImageSource? _imagen;
        /// <summary>Imagen actual (null hasta que llega la primera).</summary>
        public ImageSource? Imagen
        {
            get => _imagen;
            private set => SetProperty(ref _imagen, value);
        }

        /// <summary>Se puede llamar desde cualquier hilo.</summary>
        public void Recibir(ImagenJuego imagen)
        {
            Interlocked.Exchange(ref _pendiente, imagen);
            if (Interlocked.Exchange(ref _dibujoProgramado, 1) == 0)
                HiloInterfaz.Ejecutar(Dibujar);
        }

        private void Dibujar()
        {
            Volatile.Write(ref _dibujoProgramado, 0);
            var imagen = Interlocked.Exchange(ref _pendiente, null);
            if (imagen is null) return;

            if (_bitmap is null || _bitmap.PixelWidth != imagen.Ancho || _bitmap.PixelHeight != imagen.Alto)
            {
                _bitmap = new WriteableBitmap(imagen.Ancho, imagen.Alto, 96, 96, PixelFormats.Rgb24, null);
                Imagen = _bitmap;
            }

            _bitmap.WritePixels(new Int32Rect(0, 0, imagen.Ancho, imagen.Alto), imagen.Pixeles, imagen.Ancho * 3, 0);
        }
    }
}
