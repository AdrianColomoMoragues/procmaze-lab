using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Pantalla "Resultados": elegir ejecuciones de results/ y dibujar con ellas las gráficas
    /// de la memoria (Backend/graficas.py, mismo estilo que plot_memoria.py) o la tabla resumen.
    /// </summary>
    public class ResultadosViewModel : ViewModelBase
    {
        private static readonly JsonSerializerOptions OpcionesJson = new() { PropertyNameCaseInsensitive = true };

        private readonly IServicioPython _python;
        private readonly IServicioResultados _resultados;
        private readonly IServicioDialogos _dialogos;

        private List<EjecucionViewModel> _todas = new();
        private string? _archivoGrafico;   // última imagen generada (PNG temporal)

        // ---------- Tipo de gráfico ----------

        public IReadOnlyList<Opcion> TiposGrafico { get; } = new[]
        {
            new Opcion("curva", "Curva de aprendizaje"),
            new Opcion("generalizacion", "Generalización"),
            new Opcion("barrido", "Barrido"),
            new Opcion("tabla", "Tabla resumen"),
        };

        private Opcion _tipoSeleccionado;
        public Opcion TipoSeleccionado
        {
            get => _tipoSeleccionado;
            set
            {
                if (SetProperty(ref _tipoSeleccionado, value))
                {
                    OnPropertyChanged(nameof(EsCurva));
                    OnPropertyChanged(nameof(EsGeneralizacion));
                    OnPropertyChanged(nameof(EsTabla));
                    OnPropertyChanged(nameof(DescripcionTipo));
                    Filtrar();
                }
            }
        }

        public bool EsCurva => TipoSeleccionado.Id == "curva";
        public bool EsGeneralizacion => TipoSeleccionado.Id == "generalizacion";
        public bool EsTabla => TipoSeleccionado.Id == "tabla";

        public string DescripcionTipo => TipoSeleccionado.Id switch
        {
            "curva" => "Cómo mejora el agente mientras entrena, frente a los pasos de entorno. Con varias semillas se dibuja la media y una banda con el mínimo y el máximo (como la figura 1 de la memoria).",
            "generalizacion" => "Éxito en los niveles de entrenamiento frente a laberintos nuevos: cuánto ha memorizado y cuánto generaliza (figura 4).",
            "barrido" => "Mapas de calor del barrido de dos hiperparámetros: éxito en la evaluación y éxito medio en el entrenamiento (figura 3).",
            _ => "Éxito en la evaluación de cada ejecución, voraz y con azar, en niveles de entrenamiento y nuevos (tabla resumen de la memoria)."
        };

        // ---------- Ejecuciones ----------

        public IReadOnlyList<Opcion> FiltrosAlgoritmo { get; } = new[]
        {
            new Opcion("todos", "Todos"),
            new Opcion("dqn", "DQN"),
            new Opcion("ppo", "PPO"),
        };

        private Opcion _filtroAlgoritmo;
        public Opcion FiltroAlgoritmo
        {
            get => _filtroAlgoritmo;
            set
            {
                if (SetProperty(ref _filtroAlgoritmo, value))
                    Filtrar();
            }
        }

        /// <summary>Ejecuciones que encajan con el tipo de gráfico y el filtro.</summary>
        public ObservableCollection<EjecucionViewModel> Ejecuciones { get; } = new();

        // ---------- Opciones de la curva ----------

        public IReadOnlyList<Opcion> Metricas { get; } = new[]
        {
            new Opcion("exito", "Éxito"),
            new Opcion("pasos", "Pasos por episodio"),
            new Opcion("recompensa", "Recompensa"),
            new Opcion("entropia", "Entropía de la política (PPO)"),
        };

        private Opcion _metrica;
        public Opcion Metrica
        {
            get => _metrica;
            set => SetProperty(ref _metrica, value);
        }

        public IReadOnlyList<Opcion> Ejes { get; } = new[]
        {
            new Opcion("log", "Logarítmico"),
            new Opcion("lineal", "Lineal"),
        };

        private Opcion _eje;
        public Opcion Eje
        {
            get => _eje;
            set => SetProperty(ref _eje, value);
        }

        private int _puntos = 22;
        /// <summary>Tramos en los que se agrupan los episodios para suavizar la curva.</summary>
        public int Puntos
        {
            get => _puntos;
            set => SetProperty(ref _puntos, value);
        }

        // ---------- Opciones de generalización y tabla ----------

        public IReadOnlyList<Opcion> Politicas { get; } = new[]
        {
            new Opcion("azar", "Con azar (sortear con π · ε = 0,05)"),
            new Opcion("voraz", "Voraz (acción más probable · ε = 0)"),
        };

        private Opcion _politica;
        public Opcion Politica
        {
            get => _politica;
            set => SetProperty(ref _politica, value);
        }

        private bool _mostrarAleatorio = true;
        public bool MostrarAleatorio
        {
            get => _mostrarAleatorio;
            set => SetProperty(ref _mostrarAleatorio, value);
        }

        private string _titulo = string.Empty;
        /// <summary>Título del gráfico (vacío = el automático).</summary>
        public string Titulo
        {
            get => _titulo;
            set => SetProperty(ref _titulo, value);
        }

        // ---------- Resultado ----------

        private ImageSource? _grafico;
        public ImageSource? Grafico
        {
            get => _grafico;
            private set => SetProperty(ref _grafico, value);
        }

        public ObservableCollection<FilaResumen> Filas { get; } = new();

        private bool _generando;
        public bool Generando
        {
            get => _generando;
            private set
            {
                if (SetProperty(ref _generando, value))
                {
                    OnPropertyChanged(nameof(Libre));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool Libre => !Generando;

        private string _estado = string.Empty;
        public string Estado
        {
            get => _estado;
            set => SetProperty(ref _estado, value);
        }

        public ICommand GenerarCommand { get; }
        public ICommand GuardarCommand { get; }
        public ICommand RecargarCommand { get; }
        public ICommand QuitarSeleccionCommand { get; }
        public ICommand SeleccionarTodasCommand { get; }

        public ResultadosViewModel(IServicioPython python, IServicioResultados resultados, IServicioDialogos dialogos)
        {
            _python = python;
            _resultados = resultados;
            _dialogos = dialogos;

            _tipoSeleccionado = TiposGrafico[0];
            _filtroAlgoritmo = FiltrosAlgoritmo[0];
            _metrica = Metricas[0];
            _eje = Ejes[0];
            _politica = Politicas[0];

            GenerarCommand = new RelayCommand(async _ => await GenerarAsync(), _ => Libre && Seleccionadas().Any());
            GuardarCommand = new RelayCommand(async _ => await GuardarAsync(), _ => Libre && !EsTabla && _archivoGrafico is not null);
            RecargarCommand = new RelayCommand(_ => Recargar(), _ => Libre);
            QuitarSeleccionCommand = new RelayCommand(_ => { foreach (var e in _todas) e.Seleccionada = false; }, _ => Libre);
            // Solo las que se ven en la lista (las que encajan con el gráfico y el filtro de algoritmo)
            SeleccionarTodasCommand = new RelayCommand(_ => { foreach (var e in Ejecuciones) e.Seleccionada = true; },
                                                       _ => Libre && Ejecuciones.Count > 0);

            Recargar();
        }

        // ---------- Lista de ejecuciones ----------

        private void Recargar()
        {
            var seleccionadas = _todas.Where(e => e.Seleccionada).Select(e => e.Datos.Carpeta).ToHashSet();
            _todas = _resultados.Buscar()
                .Select(e => new EjecucionViewModel(e) { Seleccionada = seleccionadas.Contains(e.Carpeta) })
                .ToList();
            Filtrar();
            Estado = _todas.Count > 0
                ? $"{_todas.Count} ejecuciones en {_resultados.CarpetaResultados}."
                : $"No hay ejecuciones en {_resultados.CarpetaResultados}.";
        }

        /// <summary>Muestra solo las ejecuciones que sirven para el gráfico elegido.</summary>
        private void Filtrar()
        {
            Ejecuciones.Clear();
            foreach (var e in _todas.Where(Encaja))
                Ejecuciones.Add(e);
        }

        private bool Encaja(EjecucionViewModel e)
        {
            var d = e.Datos;
            if (FiltroAlgoritmo.Id != "todos" && d.Algoritmo != FiltroAlgoritmo.Id)
                return false;
            return TipoSeleccionado.Id switch
            {
                "curva" => d.TieneEntrenamiento,
                "barrido" => d.EsBarrido,
                _ => d.TieneEvaluacion,
            };
        }

        private IEnumerable<EjecucionViewModel> Seleccionadas() => Ejecuciones.Where(e => e.Seleccionada);

        // ---------- Generar ----------

        private List<string> Argumentos(string? salida)
        {
            var args = new List<string> { "--tipo", TipoSeleccionado.Id, "--runs" };
            args.AddRange(Seleccionadas().Select(e => e.Datos.Carpeta));

            if (salida is not null)
            {
                args.Add("--salida");
                args.Add(salida);
            }
            if (EsCurva)
            {
                args.AddRange(new[] { "--metrica", Metrica.Id, "--eje", Eje.Id,
                                      "--puntos", Math.Max(3, Puntos).ToString(CultureInfo.InvariantCulture) });
            }
            if (EsGeneralizacion)
                args.AddRange(new[] { "--politica", Politica.Id });
            if (MostrarAleatorio)
                args.Add("--aleatorio");
            if (!string.IsNullOrWhiteSpace(Titulo))
                args.AddRange(new[] { "--titulo", Titulo });
            return args;
        }

        private async Task GenerarAsync()
        {
            if (!_python.PythonDisponible)
            {
                Estado = $"No se encuentra Python en {_python.RutaPython}. Revisa config.json.";
                return;
            }

            Generando = true;
            Estado = "Generando...";
            try
            {
                if (EsTabla)
                {
                    var resultado = await _python.EjecutarScriptAsync("graficas.py", Argumentos(null));
                    if (!resultado.Correcto) { MostrarError(resultado); return; }

                    var respuesta = LeerRespuesta(resultado.Salida);
                    Filas.Clear();
                    if (respuesta?.Filas is not null)
                        foreach (var fila in respuesta.Filas)
                            Filas.Add(fila);
                    Estado = TextoFinal($"Tabla con {Filas.Count} ejecuciones.", respuesta);
                }
                else
                {
                    // Un archivo nuevo cada vez: evita que WPF muestre una imagen antigua de la caché
                    var carpeta = Path.Combine(Path.GetTempPath(), "ProcMaze");
                    Directory.CreateDirectory(carpeta);
                    var archivo = Path.Combine(carpeta, $"grafico_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");

                    var resultado = await _python.EjecutarScriptAsync("graficas.py", Argumentos(archivo));
                    if (!resultado.Correcto) { MostrarError(resultado); return; }

                    _archivoGrafico = archivo;
                    Grafico = CargarImagen(archivo);
                    Estado = TextoFinal("Gráfico generado.", LeerRespuesta(resultado.Salida));
                }
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo generar: {ex.Message}";
            }
            finally
            {
                Generando = false;
            }
        }

        /// <summary>Guarda el gráfico en PNG (copia) o en PDF (lo vuelve a dibujar en vectorial para LaTeX).</summary>
        private async Task GuardarAsync()
        {
            var nombre = $"{TipoSeleccionado.Id}{(EsCurva ? "_" + Metrica.Id : "")}.png";
            var ruta = _dialogos.GuardarArchivo("Guardar gráfico",
                "Imagen PNG (*.png)|*.png|PDF para LaTeX (*.pdf)|*.pdf", nombre);
            if (ruta is null || _archivoGrafico is null) return;

            Generando = true;
            try
            {
                if (Path.GetExtension(ruta).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    var resultado = await _python.EjecutarScriptAsync("graficas.py", Argumentos(ruta));
                    if (!resultado.Correcto) { MostrarError(resultado); return; }
                }
                else
                {
                    File.Copy(_archivoGrafico, ruta, overwrite: true);
                }
                Estado = $"Guardado en {ruta}";
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo guardar: {ex.Message}";
            }
            finally
            {
                Generando = false;
            }
        }

        // ---------- Utilidades ----------

        private void MostrarError(ResultadoPython resultado) =>
            Estado = $"Error: {Texto.UltimaLinea(resultado.Errores)}";

        private static string TextoFinal(string texto, Respuesta? respuesta) =>
            respuesta?.Avisos is { Count: > 0 } avisos
                ? texto + " Avisos: " + string.Join("; ", avisos)
                : texto;

        /// <summary>graficas.py escribe una línea JSON al final de stdout.</summary>
        private static Respuesta? LeerRespuesta(string salida)
        {
            var linea = salida.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                              .LastOrDefault(l => l.StartsWith('{'));
            return linea is null ? null : JsonSerializer.Deserialize<Respuesta>(linea, OpcionesJson);
        }

        /// <summary>Carga la imagen en memoria, sin dejar el archivo bloqueado.</summary>
        private static ImageSource CargarImagen(string ruta)
        {
            var imagen = new BitmapImage();
            imagen.BeginInit();
            imagen.CacheOption = BitmapCacheOption.OnLoad;
            imagen.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            imagen.UriSource = new Uri(ruta);
            imagen.EndInit();
            imagen.Freeze();
            return imagen;
        }

        private class Respuesta
        {
            public List<string>? Avisos { get; set; }
            public List<FilaResumen>? Filas { get; set; }
        }

        // ---------- Preferencias (se recuerdan entre sesiones) ----------

        /// <summary>Vuelve a buscar las ejecuciones (p. ej. tras cambiar la carpeta del proyecto en Ajustes).</summary>
        public void RecargarEjecuciones() => Recargar();

        public void AplicarPreferencias(PreferenciasResultados p)
        {
            TipoSeleccionado = TiposGrafico.FirstOrDefault(o => o.Id == p.Tipo) ?? TipoSeleccionado;
            FiltroAlgoritmo = FiltrosAlgoritmo.FirstOrDefault(o => o.Id == p.Filtro) ?? FiltroAlgoritmo;
            Metrica = Metricas.FirstOrDefault(o => o.Id == p.Metrica) ?? Metrica;
            Eje = Ejes.FirstOrDefault(o => o.Id == p.Eje) ?? Eje;
            Politica = Politicas.FirstOrDefault(o => o.Id == p.Politica) ?? Politica;
            if (p.Puntos is int puntos && puntos > 0) Puntos = puntos;
            if (p.Aleatorio is bool aleatorio) MostrarAleatorio = aleatorio;
        }

        public PreferenciasResultados ExportarPreferencias() => new()
        {
            Tipo = TipoSeleccionado.Id,
            Filtro = FiltroAlgoritmo.Id,
            Metrica = Metrica.Id,
            Eje = Eje.Id,
            Puntos = Puntos,
            Politica = Politica.Id,
            Aleatorio = MostrarAleatorio,
        };
    }
}
