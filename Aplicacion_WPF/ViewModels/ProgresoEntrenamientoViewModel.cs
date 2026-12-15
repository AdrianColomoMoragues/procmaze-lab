using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Una fila de la tabla de evaluaciones de la pestaña En marcha.</summary>
    public record FilaEvaluacion(int Semilla, string Conjunto, string Politica, string Exito, string Pasos);

    /// <summary>
    /// Estado del entrenamiento en marcha (pestaña Entrenar → En marcha): se rellena con los
    /// eventos de Backend/entrenar.py (inicio, fase, progreso, evaluacion, registro y fin).
    /// </summary>
    public class ProgresoEntrenamientoViewModel : ViewModelBase
    {
        /// <summary>Tamaño lógico del lienzo de la curva (se escala con un Viewbox).</summary>
        public const double AnchoCurva = 1000;
        public const double AltoCurva = 100;

        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

        private readonly List<Point> _puntos = new();
        private DateTime _inicio;

        // ---------- Estado general ----------

        private bool _hayDatos;
        /// <summary>false hasta que se lanza el primer entrenamiento (se muestra un texto de ayuda).</summary>
        public bool HayDatos
        {
            get => _hayDatos;
            private set => SetProperty(ref _hayDatos, value);
        }

        private string _fase = "Sin entrenamientos en marcha";
        public string Fase
        {
            get => _fase;
            set => SetProperty(ref _fase, value);
        }

        private string _carpeta = string.Empty;
        /// <summary>results/&lt;experimento&gt;/&lt;fecha&gt; donde se guarda todo.</summary>
        public string Carpeta
        {
            get => _carpeta;
            private set => SetProperty(ref _carpeta, value);
        }

        private string _detalle = string.Empty;
        /// <summary>Algoritmo y dispositivo (p. ej. "PPO · NVIDIA GeForce RTX 5080").</summary>
        public string Detalle
        {
            get => _detalle;
            private set => SetProperty(ref _detalle, value);
        }

        // ---------- Cifras ----------

        private double _fraccion;
        /// <summary>Progreso de 0 a 1 de todos los entrenamientos (semillas y valores del barrido).</summary>
        public double Fraccion
        {
            get => _fraccion;
            private set => SetProperty(ref _fraccion, value);
        }

        private string _textoPasos = "—";
        public string TextoPasos { get => _textoPasos; private set => SetProperty(ref _textoPasos, value); }

        private string _textoPorcentaje = string.Empty;
        public string TextoPorcentaje { get => _textoPorcentaje; private set => SetProperty(ref _textoPorcentaje, value); }

        private string _velocidad = "—";
        public string Velocidad { get => _velocidad; private set => SetProperty(ref _velocidad, value); }

        private string _restante = "—";
        public string Restante { get => _restante; private set => SetProperty(ref _restante, value); }

        private string _transcurrido = "—";
        public string Transcurrido { get => _transcurrido; private set => SetProperty(ref _transcurrido, value); }

        private string _episodios = "—";
        public string Episodios { get => _episodios; private set => SetProperty(ref _episodios, value); }

        private string _exito = "—";
        /// <summary>Éxito en los últimos 100 episodios de entrenamiento.</summary>
        public string Exito { get => _exito; private set => SetProperty(ref _exito, value); }

        private string _metricas = "—";
        /// <summary>ε y pérdida (DQN) o entropía y pérdida de la política (PPO).</summary>
        public string Metricas { get => _metricas; private set => SetProperty(ref _metricas, value); }

        // ---------- Curva, evaluaciones y registro ----------

        private PointCollection _curva = new();
        /// <summary>Éxito (100 últimos episodios) frente a los pasos de todos los entrenamientos.</summary>
        public PointCollection Curva
        {
            get => _curva;
            private set => SetProperty(ref _curva, value);
        }

        public ObservableCollection<FilaEvaluacion> Evaluaciones { get; } = new();
        public ObservableCollection<string> Registro { get; } = new();

        /// <summary>Lo deja todo en blanco al lanzar un entrenamiento nuevo.</summary>
        public void Reiniciar(string experimento)
        {
            HayDatos = true;
            _inicio = DateTime.Now;
            _puntos.Clear();
            Curva = new PointCollection();
            Evaluaciones.Clear();
            Registro.Clear();
            Fraccion = 0;
            TextoPasos = "—";
            TextoPorcentaje = string.Empty;
            Velocidad = Restante = Transcurrido = Episodios = Exito = Metricas = "—";
            Carpeta = string.Empty;
            Detalle = string.Empty;
            Fase = $"Preparando {experimento}... (cargar PyTorch y crear los entornos tarda unos segundos)";
            Anotar($"Lanzado {experimento}");
        }

        public void Anotar(string texto)
        {
            Registro.Insert(0, $"{DateTime.Now:HH:mm:ss}  {texto}");
            while (Registro.Count > 300)
                Registro.RemoveAt(Registro.Count - 1);
        }

        public void Procesar(EventoJuego e)
        {
            switch (e.Tipo)
            {
                case "inicio":
                    Carpeta = e.Carpeta;
                    Detalle = $"{e.Algoritmo.ToUpperInvariant()} · {e.Dispositivo} · {e.Entrenamientos} entrenamiento(s)";
                    TextoPasos = $"0 / {Pasos(e.PasosTotales)} pasos";
                    break;

                case "fase":
                    Fase = e.Texto;
                    Anotar(e.Texto);
                    break;

                case "registro":
                    Anotar(e.Texto);
                    break;

                case "progreso":
                    ActualizarCifras(e);
                    break;

                case "evaluacion":
                    Evaluaciones.Add(new FilaEvaluacion(e.Semilla, e.Conjunto, e.Politica,
                                                        e.TasaExito.ToString("P0", Es),
                                                        e.PasosMedios.ToString("0", Es)));
                    break;

                case "fin":
                    Transcurrido = Duracion(e.TiempoS);
                    if (!e.Detenido)
                    {
                        Fraccion = 1;
                        TextoPorcentaje = "100 %";
                        Restante = "0 s";
                    }
                    Fase = e.Detenido
                        ? "Detenido: el modelo se ha guardado tal como estaba"
                        : $"Terminado en {Duracion(e.TiempoS)}{ResumenFinal(e.Resumen)}";
                    break;
            }
        }

        private void ActualizarCifras(EventoJuego e)
        {
            Fraccion = e.PasosGlobalTotal > 0 ? Math.Clamp((double)e.PasosGlobal / e.PasosGlobalTotal, 0, 1) : 0;
            TextoPorcentaje = Fraccion.ToString("P1", Es);
            TextoPasos = $"{Pasos(e.PasosGlobal)} / {Pasos(e.PasosGlobalTotal)} pasos";
            Velocidad = $"{e.Velocidad.ToString("N0", Es)} pasos/s";
            Restante = e.RestanteS is double r ? Duracion(r) : "—";
            Transcurrido = Duracion((DateTime.Now - _inicio).TotalSeconds);
            Episodios = e.Episodios.ToString("N0", Es);
            Exito = e.Exito100 is double exito ? exito.ToString("P0", Es) : "—";

            var partes = new List<string>();
            if (e.Epsilon is double eps) partes.Add($"ε {eps.ToString("0.000", Es)}");
            if (e.Entropia is double ent) partes.Add($"entropía {ent.ToString("0.000", Es)}");
            if (e.Perdida is double per) partes.Add($"pérdida {per.ToString("0.0000", Es)}");
            Metricas = partes.Count > 0 ? string.Join(" · ", partes) : "—";

            // Un punto por avance de al menos 1/1000 del total, para que la curva no crezca sin límite
            if (e.Exito100 is double y)
            {
                double x = Fraccion * AnchoCurva;
                if (_puntos.Count == 0 || x - _puntos[^1].X >= 1)
                {
                    _puntos.Add(new Point(x, AltoCurva * (1 - y)));
                    Curva = new PointCollection(_puntos);
                }
            }
        }

        /// <summary>" · éxito en niveles nuevos 45 %" a partir de summary.json, si lo hay.</summary>
        private static string ResumenFinal(JsonElement? resumen)
        {
            if (resumen is not JsonElement r || r.ValueKind != JsonValueKind.Object)
                return string.Empty;
            var partes = new List<string>();
            foreach (var (clave, nombre) in new[] { ("train", "niveles de entrenamiento"), ("test", "niveles nuevos") })
            {
                if (r.TryGetProperty(clave, out var bloque)
                    && bloque.TryGetProperty("success_rate", out var tasa)
                    && tasa.TryGetProperty("mean", out var media)
                    && media.ValueKind == JsonValueKind.Number)
                    partes.Add($"{nombre} {media.GetDouble().ToString("P0", Es)}");
            }
            return partes.Count > 0 ? " · éxito en " + string.Join(", ", partes) : string.Empty;
        }

        /// <summary>1234567 → "1,23 M"; 25000 → "25 k".</summary>
        public static string Pasos(long pasos) => pasos switch
        {
            >= 1_000_000 => (pasos / 1e6).ToString("0.##", Es) + " M",
            >= 10_000 => (pasos / 1e3).ToString("0.#", Es) + " k",
            _ => pasos.ToString("N0", Es),
        };

        /// <summary>3725 s → "1 h 02 min"; 95 s → "1 min 35 s".</summary>
        public static string Duracion(double segundos)
        {
            if (double.IsNaN(segundos) || segundos < 0) return "—";
            var t = TimeSpan.FromSeconds(Math.Min(segundos, TimeSpan.MaxValue.TotalSeconds / 2));
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours} h {t.Minutes:00} min";
            if (t.TotalMinutes >= 1) return $"{t.Minutes} min {t.Seconds:00} s";
            return $"{t.Seconds} s";
        }
    }
}
