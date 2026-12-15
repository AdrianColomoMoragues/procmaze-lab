using System.Collections.Generic;
using System.Collections.ObjectModel;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Una flecha del historial.</summary>
    public class AccionHistorial : ViewModelBase
    {
        public AccionHistorial(string nombre, bool vueltaAtras)
        {
            Nombre = nombre;
            VueltaAtras = vueltaAtras;
        }

        public string Nombre { get; }

        /// <summary>Deshace el movimiento anterior (↑ tras ↓, ← tras →...).</summary>
        public bool VueltaAtras { get; }

        private bool _choque;
        /// <summary>No ha movido nada: ha chocado contra una pared.</summary>
        public bool Choque
        {
            get => _choque;
            set => SetProperty(ref _choque, value);
        }
    }

    /// <summary>
    /// Historial de acciones (pantalla Test): las últimas 20 flechas que ha elegido el agente
    /// y cuántas veces ha chocado o ha vuelto sobre sus pasos en el episodio.
    /// Sirve para ver los bucles en los que se queda atascado.
    /// </summary>
    public class HistorialViewModel : ViewModelBase
    {
        private const int Maximo = 20;
        private static readonly string[] NombresPorDefecto = { "↑", "→", "↓", "←" };

        private IReadOnlyList<string> _nombres = NombresPorDefecto;
        private int _accionAnterior = -1;
        private bool _anteriorSeMovio;
        private bool _reiniciarAlSiguiente;

        public ObservableCollection<AccionHistorial> Acciones { get; } = new();

        private int _choques;
        public int Choques
        {
            get => _choques;
            private set => SetProperty(ref _choques, value);
        }

        private int _vueltasAtras;
        public int VueltasAtras
        {
            get => _vueltasAtras;
            private set => SetProperty(ref _vueltasAtras, value);
        }

        public void Configurar(IReadOnlyList<string>? nombres)
        {
            _nombres = nombres ?? NombresPorDefecto;
            Limpiar();
        }

        /// <summary>En cada decisión.</summary>
        public void Agregar(EventoJuego decision)
        {
            if (_reiniciarAlSiguiente)
                Limpiar();

            int a = decision.Accion;
            string nombre = a >= 0 && a < _nombres.Count ? _nombres[a] : a.ToString();

            // Con las 4 acciones (↑ → ↓ ←) la contraria está a dos posiciones: ↑↔↓, →↔←
            bool vuelta = _nombres.Count == 4 && _accionAnterior >= 0 && _anteriorSeMovio
                          && a == (_accionAnterior + 2) % 4;
            if (vuelta) VueltasAtras++;

            Acciones.Add(new AccionHistorial(nombre, vuelta));
            if (Acciones.Count > Maximo)
                Acciones.RemoveAt(0);

            _accionAnterior = a;
            _anteriorSeMovio = true;   // se corrige en Paso() si ha chocado
        }

        /// <summary>Tras el paso: si la imagen no ha cambiado, la última acción ha chocado.</summary>
        public void Paso(bool choque)
        {
            if (!choque || Acciones.Count == 0) return;
            Acciones[^1].Choque = true;
            Choques++;
            _anteriorSeMovio = false;
        }

        /// <summary>Al terminar un episodio: se queda a la vista hasta que empiece el siguiente.</summary>
        public void FinEpisodio() => _reiniciarAlSiguiente = true;

        public void Limpiar()
        {
            Acciones.Clear();
            Choques = 0;
            VueltasAtras = 0;
            _accionAnterior = -1;
            _anteriorSeMovio = false;
            _reiniciarAlSiguiente = false;
        }
    }
}
