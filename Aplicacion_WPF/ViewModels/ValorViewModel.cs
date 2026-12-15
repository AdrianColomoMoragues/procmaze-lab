using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Gráfica en vivo del valor del estado a lo largo del episodio (pantalla Test):
    ///  - PPO: V(s), lo que el crítico espera ganar desde ahí.
    ///  - DQN: max_a Q(s, a), el valor de la mejor acción.
    /// Si el agente va bien encaminado la curva sube al acercarse al objetivo (ecuación de Bellman).
    /// </summary>
    public class ValorViewModel : ViewModelBase
    {
        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

        private readonly List<double> _valores = new();
        private bool _reiniciarAlSiguiente;

        private PointCollection _puntos = new();
        /// <summary>Puntos de la línea (x = paso, y = −valor, porque en pantalla y crece hacia abajo).</summary>
        public PointCollection Puntos
        {
            get => _puntos;
            private set => SetProperty(ref _puntos, value);
        }

        private string _titulo = "Valor del estado";
        public string Titulo
        {
            get => _titulo;
            private set => SetProperty(ref _titulo, value);
        }

        private string _actual = string.Empty;
        public string Actual
        {
            get => _actual;
            private set => SetProperty(ref _actual, value);
        }

        private string _maximo = string.Empty;
        public string Maximo
        {
            get => _maximo;
            private set => SetProperty(ref _maximo, value);
        }

        private string _minimo = string.Empty;
        public string Minimo
        {
            get => _minimo;
            private set => SetProperty(ref _minimo, value);
        }

        private bool _hayDatos;
        /// <summary>Hacen falta al menos dos puntos para dibujar la línea.</summary>
        public bool HayDatos
        {
            get => _hayDatos;
            private set => SetProperty(ref _hayDatos, value);
        }

        public void Configurar(string algoritmo)
        {
            Titulo = algoritmo == "ppo" ? "V(s) a lo largo del episodio" : "max Q(s, a) a lo largo del episodio";
            Limpiar();
        }

        /// <summary>En cada decisión: añade el valor del estado actual.</summary>
        public void Agregar(EventoJuego decision)
        {
            if (_reiniciarAlSiguiente)
            {
                _valores.Clear();
                _reiniciarAlSiguiente = false;
            }

            double? valor = decision.TipoValores == "prob"
                ? decision.Valor
                : decision.Valores is { Count: > 0 } q ? (double?)q.Max() : null;
            if (valor is not double v) return;

            _valores.Add(v);

            var puntos = new PointCollection(_valores.Count);
            for (int i = 0; i < _valores.Count; i++)
                puntos.Add(new Point(i, -_valores[i]));
            puntos.Freeze();
            Puntos = puntos;

            Actual = v.ToString("0.00", Es);
            Maximo = _valores.Max().ToString("0.00", Es);
            Minimo = _valores.Min().ToString("0.00", Es);
            HayDatos = _valores.Count >= 2;
        }

        /// <summary>Al terminar un episodio: la curva se queda a la vista hasta que empiece el siguiente.</summary>
        public void FinEpisodio() => _reiniciarAlSiguiente = true;

        public void Limpiar()
        {
            _valores.Clear();
            _reiniciarAlSiguiente = false;
            Puntos = new PointCollection();
            Actual = Maximo = Minimo = string.Empty;
            HayDatos = false;
        }
    }
}
