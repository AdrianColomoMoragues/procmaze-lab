using System.Globalization;
using System.Threading.Tasks;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Marcador que se dibuja encima del juego en Jugar y en Test, como en un videojuego:
    /// episodio, pasos, recompensa, racha de éxitos seguidos y éxitos totales.
    /// Al terminar cada episodio muestra un aviso grande durante un momento.
    /// </summary>
    public class MarcadorViewModel : ViewModelBase
    {
        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
        private int _idMensaje;

        private bool _activo;
        /// <summary>Se muestra desde que empieza la primera partida.</summary>
        public bool Activo
        {
            get => _activo;
            private set => SetProperty(ref _activo, value);
        }

        private int _episodio;
        public int Episodio
        {
            get => _episodio;
            private set => SetProperty(ref _episodio, value);
        }

        private int _pasos;
        public int Pasos
        {
            get => _pasos;
            private set => SetProperty(ref _pasos, value);
        }

        private string _recompensa = "0";
        public string Recompensa
        {
            get => _recompensa;
            private set => SetProperty(ref _recompensa, value);
        }

        private int _racha;
        /// <summary>Éxitos seguidos (vuelve a 0 al fallar un nivel).</summary>
        public int Racha
        {
            get => _racha;
            private set => SetProperty(ref _racha, value);
        }

        private int _mejorRacha;
        public int MejorRacha
        {
            get => _mejorRacha;
            private set => SetProperty(ref _mejorRacha, value);
        }

        private string _exitos = "0/0";
        /// <summary>Éxitos / episodios terminados.</summary>
        public string Exitos
        {
            get => _exitos;
            private set => SetProperty(ref _exitos, value);
        }

        private string _mensaje = string.Empty;
        /// <summary>Aviso grande en el centro ("¡NIVEL SUPERADO!"); vacío = no se ve.</summary>
        public string Mensaje
        {
            get => _mensaje;
            private set => SetProperty(ref _mensaje, value);
        }

        private bool _mensajeExito;
        /// <summary>true: el aviso es de éxito (verde); false: de fallo (rojo).</summary>
        public bool MensajeExito
        {
            get => _mensajeExito;
            private set => SetProperty(ref _mensajeExito, value);
        }

        private int _numExitos;
        private int _terminados;

        /// <summary>Al empezar una partida o un test.</summary>
        public void Reiniciar()
        {
            _numExitos = 0;
            _terminados = 0;
            Episodio = 1;
            Pasos = 0;
            Recompensa = "0";
            Racha = 0;
            MejorRacha = 0;
            Exitos = "0/0";
            Mensaje = string.Empty;
            Activo = true;
        }

        /// <summary>En cada paso (evento "paso").</summary>
        public void Paso(int episodio, int pasos, double recompensa)
        {
            Episodio = episodio;
            Pasos = pasos;
            Recompensa = recompensa.ToString("0.##", Es);
        }

        /// <summary>Al terminar un episodio (evento "episodio").</summary>
        public void FinEpisodio(bool exito, double recompensa, int pasos)
        {
            _terminados++;
            Pasos = pasos;
            Recompensa = recompensa.ToString("0.##", Es);

            if (exito)
            {
                _numExitos++;
                Racha++;
                if (Racha > MejorRacha) MejorRacha = Racha;
            }
            else
            {
                Racha = 0;
            }
            Exitos = $"{_numExitos}/{_terminados}";

            MostrarMensaje(exito ? "¡NIVEL SUPERADO!" : "NIVEL FALLADO", exito);
            Sonidos.Instancia.Reproducir(exito ? Sonido.Exito : Sonido.Fallo);
        }

        /// <summary>Muestra el aviso 1,5 s (si llega otro antes, el nuevo lo sustituye).</summary>
        private async void MostrarMensaje(string texto, bool exito)
        {
            int id = ++_idMensaje;
            MensajeExito = exito;
            Mensaje = texto;
            await Task.Delay(1500);
            if (id == _idMensaje)
                Mensaje = string.Empty;
        }
    }
}
