using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Una barra del panel: una acción con su valor.</summary>
    public class BarraAccion : ViewModelBase
    {
        public BarraAccion(string nombre)
        {
            Nombre = nombre;
        }

        public string Nombre { get; }

        private double _proporcion;
        /// <summary>Longitud de la barra, de 0 a 1.</summary>
        public double Proporcion
        {
            get => _proporcion;
            set => SetProperty(ref _proporcion, value);
        }

        private string _texto = string.Empty;
        /// <summary>Valor escrito junto a la barra (Q con dos decimales o probabilidad en %).</summary>
        public string Texto
        {
            get => _texto;
            set => SetProperty(ref _texto, value);
        }

        private bool _elegida;
        public bool Elegida
        {
            get => _elegida;
            set => SetProperty(ref _elegida, value);
        }
    }

    /// <summary>
    /// Panel "Lo que piensa el agente" de la pantalla Test: en cada paso muestra
    ///  - DQN: los valores Q(s, a) de cada acción (Tema 7, parte 1), y si la acción ha sido al azar por ε.
    ///  - PPO: las probabilidades π(a|s) de la política y el valor V(s) del crítico (Tema 7, parte 2).
    /// </summary>
    public class PensamientoViewModel : ViewModelBase
    {
        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
        private static readonly string[] NombresPorDefecto = { "↑", "→", "↓", "←" };

        private string _algoritmo = string.Empty;
        private string _politica = string.Empty;

        public ObservableCollection<BarraAccion> Barras { get; } = new();

        private bool _hayDatos;
        public bool HayDatos
        {
            get => _hayDatos;
            private set => SetProperty(ref _hayDatos, value);
        }

        private string _titulo = string.Empty;
        public string Titulo
        {
            get => _titulo;
            private set => SetProperty(ref _titulo, value);
        }

        private string _explicacion = string.Empty;
        public string Explicacion
        {
            get => _explicacion;
            private set => SetProperty(ref _explicacion, value);
        }

        private string _accionTexto = string.Empty;
        /// <summary>Qué acción ha elegido y por qué.</summary>
        public string AccionTexto
        {
            get => _accionTexto;
            private set => SetProperty(ref _accionTexto, value);
        }

        private string _valorEstado = string.Empty;
        /// <summary>V(s) del crítico de PPO (vacío en DQN).</summary>
        public string ValorEstado
        {
            get => _valorEstado;
            private set => SetProperty(ref _valorEstado, value);
        }

        // ---------- Seguridad de la decisión ----------

        private double _confianza;
        /// <summary>De 0 a 1 (lo calcula procgen_test.py).</summary>
        public double Confianza
        {
            get => _confianza;
            private set => SetProperty(ref _confianza, value);
        }

        private string _confianzaTexto = string.Empty;
        public string ConfianzaTexto
        {
            get => _confianzaTexto;
            private set => SetProperty(ref _confianzaTexto, value);
        }

        private bool _duda;
        /// <summary>La mejor acción y la segunda casi empatan.</summary>
        public bool Duda
        {
            get => _duda;
            private set => SetProperty(ref _duda, value);
        }

        private string _explicacionSeguridad = string.Empty;
        public string ExplicacionSeguridad
        {
            get => _explicacionSeguridad;
            private set => SetProperty(ref _explicacionSeguridad, value);
        }

        /// <summary>Se llama al arrancar el test (evento "listo").</summary>
        public void Configurar(string algoritmo, IReadOnlyList<string>? acciones, string politica)
        {
            _algoritmo = algoritmo;
            _politica = politica;

            Barras.Clear();
            foreach (var nombre in acciones ?? NombresPorDefecto)
                Barras.Add(new BarraAccion(nombre));

            ExplicacionSeguridad = algoritmo == "ppo"
                ? "1 − entropía de π: 100 % si está segura de una acción, 0 % si todas le parecen igual de buenas."
                : "Ventaja del mejor Q sobre el segundo, relativa a la diferencia entre el mejor y el peor.";

            if (algoritmo == "ppo")
            {
                Titulo = "Política π(a|s)";
                Explicacion = "Probabilidad de cada acción en esta imagen. V(s) es la recompensa que el crítico espera conseguir desde aquí.";
            }
            else
            {
                Titulo = "Valores Q(s, a)";
                Explicacion = "Recompensa futura que espera si hace cada acción en esta imagen. La voraz elige la de mayor Q.";
            }
            AccionTexto = string.Empty;
            ValorEstado = string.Empty;
            HayDatos = false;
        }

        /// <summary>Se llama en cada paso (evento "decision").</summary>
        public void Actualizar(EventoJuego decision)
        {
            var valores = decision.Valores;
            if (valores is null || valores.Count == 0) return;

            // Por si el número de acciones no coincide con el anunciado
            if (Barras.Count != valores.Count)
            {
                Barras.Clear();
                for (int i = 0; i < valores.Count; i++)
                    Barras.Add(new BarraAccion(i < NombresPorDefecto.Length && valores.Count == 4 ? NombresPorDefecto[i] : i.ToString()));
            }

            bool esProbabilidad = decision.TipoValores == "prob";
            double minimo = valores.Min(), maximo = valores.Max();

            for (int i = 0; i < valores.Count; i++)
            {
                var barra = Barras[i];
                double v = valores[i];
                if (esProbabilidad)
                {
                    barra.Proporcion = v;
                    barra.Texto = v.ToString("P0", Es);
                }
                else
                {
                    // Los Q de un estado suelen ser parecidos: se escala entre el menor y el mayor
                    // para que se vean las diferencias (la barra más corta no llega a 0).
                    barra.Proporcion = maximo - minimo > 1e-9 ? 0.15 + 0.85 * (v - minimo) / (maximo - minimo) : 1.0;
                    barra.Texto = v.ToString("0.00", Es);
                }
                barra.Elegida = i == decision.Accion;
            }

            string nombre = decision.Accion >= 0 && decision.Accion < Barras.Count ? Barras[decision.Accion].Nombre : "?";
            if (esProbabilidad)
            {
                double p = decision.Accion < valores.Count ? valores[decision.Accion] : 0;
                AccionTexto = _politica == "probable"
                    ? $"Elige {nombre}: la más probable"
                    : $"Elige {nombre}: sorteada con π ({p.ToString("P0", Es)})";
                ValorEstado = decision.Valor is double vs ? $"V(s) = {vs.ToString("0.00", Es)}" : string.Empty;
            }
            else
            {
                AccionTexto = decision.Azar
                    ? $"Elige {nombre}: al azar (ε)"
                    : $"Elige {nombre}: la de mayor Q";
                ValorEstado = string.Empty;
            }
            Confianza = decision.Confianza;
            Duda = decision.Duda;
            ConfianzaTexto = decision.Confianza.ToString("P0", Es);
            HayDatos = true;
        }

        public void Limpiar()
        {
            foreach (var barra in Barras)
            {
                barra.Proporcion = 0;
                barra.Texto = string.Empty;
                barra.Elegida = false;
            }
            AccionTexto = string.Empty;
            ValorEstado = string.Empty;
            Confianza = 0;
            ConfianzaTexto = string.Empty;
            Duda = false;
            HayDatos = false;
        }
    }
}
