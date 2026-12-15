using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using Aplicacion_WPF.Core;

namespace Aplicacion_WPF.Services
{
    public enum Sonido
    {
        Clic,   // cualquier botón, casilla o desplegable
        Exito,  // nivel superado
        Fallo   // nivel fallado
    }

    /// <summary>
    /// Efectos de sonido de la aplicación (archivos .wav de la carpeta Sonidos, junto al ejecutable).
    /// Es una única instancia compartida (Sonidos.Instancia) para que el clic se pueda
    /// enganchar a todos los botones desde App.xaml.cs y el interruptor del menú la active o la silencie.
    /// </summary>
    public sealed class Sonidos : ViewModelBase
    {
        public static Sonidos Instancia { get; } = new();

        private readonly Dictionary<Sonido, SoundPlayer> _reproductores = new();

        private Sonidos()
        {
            Cargar(Sonido.Clic, "clic.wav");
            Cargar(Sonido.Exito, "exito.wav");
            Cargar(Sonido.Fallo, "fallo.wav");
        }

        private bool _activado = true;
        /// <summary>Interruptor de sonido del menú principal.</summary>
        public bool Activado
        {
            get => _activado;
            set => SetProperty(ref _activado, value);
        }

        public void Reproducir(Sonido sonido)
        {
            if (!Activado || !_reproductores.TryGetValue(sonido, out var reproductor))
                return;
            try
            {
                reproductor.Play();   // asíncrono: no bloquea la interfaz
            }
            catch (Exception)
            {
                // Sin dispositivo de audio: se ignora
            }
        }

        private void Cargar(Sonido sonido, string archivo)
        {
            var ruta = Path.Combine(AppContext.BaseDirectory, "Sonidos", archivo);
            if (!File.Exists(ruta)) return;
            try
            {
                var reproductor = new SoundPlayer(ruta);
                reproductor.Load();   // se lee ahora para que el primer clic no tarde
                _reproductores[sonido] = reproductor;
            }
            catch (Exception)
            {
                // Archivo dañado: ese sonido no se reproduce
            }
        }
    }
}
