using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Pantalla "Entrenar". Configurar genera un config.json con las mismas claves que los YAML del
    /// proyecto (agent.params, env, train, seeds, eval y sweep) y lo entrena con Backend/entrenar.py;
    /// la pestaña En marcha muestra el progreso (ProgresoEntrenamientoViewModel).
    /// </summary>
    public class EntrenarViewModel : ViewModelBase
    {
        private readonly IServicioModelos _modelos;
        private readonly IServicioPython _python;
        private readonly IServicioDialogos _dialogos;
        private readonly Action _alTerminar;
        private ISesionJuego? _sesion;
        private bool _finRecibido;
        private List<ModeloEntrenado> _todosLosModelos = new();

        // ---------- Método ----------

        public IReadOnlyList<Opcion> Metodos { get; } = new[]
        {
            new Opcion("dqn", "DQN"),
            new Opcion("ppo", "PPO"),
        };

        private Opcion _metodoSeleccionado;
        public Opcion MetodoSeleccionado
        {
            get => _metodoSeleccionado;
            set
            {
                if (SetProperty(ref _metodoSeleccionado, value))
                    AlCambiarMetodo();
            }
        }

        public bool EsPpo => MetodoSeleccionado.Id == "ppo";

        public string DescripcionMetodo => EsPpo
            ? "Gradiente de política (Tema 7, parte 2): un actor que decide y un crítico que valora, jugando en muchos entornos a la vez."
            : "Deep Q-Network (Tema 7, parte 1): aprende los valores Q con una red, una memoria de repetición y una red objetivo.";

        public string TituloParametros => $"Hiperparámetros de {MetodoSeleccionado.Nombre}";

        /// <summary>Hiperparámetros del método elegido (agent.params).</summary>
        public ObservableCollection<ParametroViewModel> Parametros { get; } = new();

        // ---------- Punto de partida ----------

        public IReadOnlyList<Opcion> OpcionesInicio { get; } = new[]
        {
            new Opcion("cero", "Desde cero"),
            new Opcion("continuar", "Continuar modelo"),
        };

        private Opcion _inicioSeleccionado;
        public Opcion InicioSeleccionado
        {
            get => _inicioSeleccionado;
            set
            {
                if (SetProperty(ref _inicioSeleccionado, value))
                    OnPropertyChanged(nameof(ContinuarModelo));
            }
        }

        /// <summary>true si se parte de un modelo ya entrenado (se muestra su selector).</summary>
        public bool ContinuarModelo => InicioSeleccionado.Id == "continuar";

        /// <summary>Modelos del mismo método y juego que se pueden seguir entrenando.</summary>
        public ObservableCollection<ModeloEntrenado> ModelosExistentes { get; } = new();

        private ModeloEntrenado? _modeloBase;
        public ModeloEntrenado? ModeloBase
        {
            get => _modeloBase;
            set => SetProperty(ref _modeloBase, value);
        }

        private string _avisoModelos = string.Empty;
        /// <summary>Mensaje cuando no hay modelos que continuar (vacío si los hay).</summary>
        public string AvisoModelos
        {
            get => _avisoModelos;
            private set => SetProperty(ref _avisoModelos, value);
        }

        // ---------- Experimento y entorno ----------

        private string _nombreExperimento = "dqn_nuevo";
        public string NombreExperimento
        {
            get => _nombreExperimento;
            set => SetProperty(ref _nombreExperimento, value);
        }

        public IReadOnlyList<JuegoProcgen> Juegos { get; } = CatalogoJuegos.Todos;

        private JuegoProcgen? _juegoSeleccionado;
        public JuegoProcgen? JuegoSeleccionado
        {
            get => _juegoSeleccionado;
            set
            {
                if (SetProperty(ref _juegoSeleccionado, value))
                    FiltrarModelos();
            }
        }

        public IReadOnlyList<string> Dificultades { get; } = new[] { "easy", "hard" };

        private string _dificultad = "easy";
        public string Dificultad
        {
            get => _dificultad;
            set => SetProperty(ref _dificultad, value);
        }

        // ---------- Entrenamiento ----------

        private int _nivelInicial;
        public int NivelInicial
        {
            get => _nivelInicial;
            set => SetProperty(ref _nivelInicial, value);
        }

        private int _numNiveles = 10;
        private int _ultimoNumNiveles = 10;   // para recuperarlo al desmarcar "ilimitados"
        /// <summary>Niveles distintos de entrenamiento (train.levels.num_levels). 0 = ilimitados.</summary>
        public int NumNiveles
        {
            get => _numNiveles;
            set
            {
                if (SetProperty(ref _numNiveles, value))
                {
                    if (value > 0) _ultimoNumNiveles = value;
                    OnPropertyChanged(nameof(NivelesIlimitados));
                    OnPropertyChanged(nameof(NivelesLimitados));
                }
            }
        }

        /// <summary>
        /// Entrenar con niveles ilimitados (∞): num_levels = 0, un laberinto nuevo al azar en cada episodio.
        /// </summary>
        public bool NivelesIlimitados
        {
            get => NumNiveles == 0;
            set => NumNiveles = value ? 0 : _ultimoNumNiveles;
        }

        /// <summary>Lo contrario: el número de niveles solo se puede escribir si no son ilimitados.</summary>
        public bool NivelesLimitados => !NivelesIlimitados;

        private long _pasosTotales = 400_000;
        public long PasosTotales
        {
            get => _pasosTotales;
            set => SetProperty(ref _pasosTotales, value);
        }

        private int _numEntornos = 64;
        /// <summary>Solo PPO (train.num_envs).</summary>
        public int NumEntornos
        {
            get => _numEntornos;
            set => SetProperty(ref _numEntornos, value);
        }

        // ---------- Semillas ----------

        private int _numSemillas = 1;
        public int NumSemillas
        {
            get => _numSemillas;
            set
            {
                if (SetProperty(ref _numSemillas, value))
                    OnPropertyChanged(nameof(SemillasTexto));
            }
        }

        private int _semillaInicial;
        public int SemillaInicial
        {
            get => _semillaInicial;
            set
            {
                if (SetProperty(ref _semillaInicial, value))
                    OnPropertyChanged(nameof(SemillasTexto));
            }
        }

        /// <summary>Lista que iría a "seeds:" en el YAML.</summary>
        public string SemillasTexto =>
            NumSemillas > 0
                ? "Semillas: " + string.Join(", ", Enumerable.Range(SemillaInicial, NumSemillas))
                : "Semillas: ninguna";

        // ---------- Evaluación ----------

        private int _episodiosEvaluacion = 100;
        public int EpisodiosEvaluacion
        {
            get => _episodiosEvaluacion;
            set => SetProperty(ref _episodiosEvaluacion, value);
        }

        // ---------- Barrido ----------

        private bool _hacerBarrido;
        public bool HacerBarrido
        {
            get => _hacerBarrido;
            set => SetProperty(ref _hacerBarrido, value);
        }

        /// <summary>Solo los parámetros numéricos se pueden barrer.</summary>
        public ObservableCollection<ParametroViewModel> ParametrosBarrido { get; } = new();

        private ParametroViewModel? _parametroBarrido;
        public ParametroViewModel? ParametroBarrido
        {
            get => _parametroBarrido;
            set => SetProperty(ref _parametroBarrido, value);
        }

        private string _valoresBarrido = "0.00003, 0.0001, 0.0003, 0.001, 0.003";
        public string ValoresBarrido
        {
            get => _valoresBarrido;
            set => SetProperty(ref _valoresBarrido, value);
        }

        // ---------- Entrenamiento en marcha ----------

        /// <summary>Progreso, curva, evaluaciones y registro (pestaña En marcha).</summary>
        public ProgresoEntrenamientoViewModel Progreso { get; } = new();

        private bool _entrenando;
        public bool Entrenando
        {
            get => _entrenando;
            private set
            {
                if (SetProperty(ref _entrenando, value))
                {
                    OnPropertyChanged(nameof(Libre));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        /// <summary>Las opciones solo se pueden cambiar si no hay un entrenamiento en marcha.</summary>
        public bool Libre => !Entrenando;

        private bool _deteniendo;

        private int _pestanaSeleccionada;
        /// <summary>0 = Configurar, 1 = En marcha (al lanzar un entrenamiento se pasa a En marcha).</summary>
        public int PestanaSeleccionada
        {
            get => _pestanaSeleccionada;
            set => SetProperty(ref _pestanaSeleccionada, value);
        }

        private string _mensaje = string.Empty;
        /// <summary>Error de las opciones o estado del último lanzamiento (bajo los botones).</summary>
        public string Mensaje
        {
            get => _mensaje;
            private set => SetProperty(ref _mensaje, value);
        }

        public ICommand EntrenarCommand { get; }
        public ICommand DetenerCommand { get; }
        public ICommand AbrirCarpetaResultadosCommand { get; }
        public ICommand VerEnMarchaCommand { get; }

        /// <param name="alTerminar">Al acabar un entrenamiento: Test y Resultados vuelven a buscar modelos y ejecuciones.</param>
        public EntrenarViewModel(IServicioModelos modelos, IServicioPython python, IServicioDialogos dialogos, Action alTerminar)
        {
            _modelos = modelos;
            _python = python;
            _dialogos = dialogos;
            _alTerminar = alTerminar;

            EntrenarCommand = new RelayCommand(_ => Entrenar(), _ => !Entrenando);
            DetenerCommand = new RelayCommand(_ => Detener(), _ => Entrenando && !_deteniendo);
            AbrirCarpetaResultadosCommand = new RelayCommand(_ => AbrirCarpetaResultados(),
                                                             _ => !string.IsNullOrEmpty(Progreso.Carpeta));
            VerEnMarchaCommand = new RelayCommand(_ => PestanaSeleccionada = 1);
            _todosLosModelos = _modelos.Buscar().ToList();

            _metodoSeleccionado = Metodos[0];
            _inicioSeleccionado = OpcionesInicio[0];
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == "maze");
            AlCambiarMetodo();
        }

        /// <summary>Deja en la lista solo los modelos del método y juego elegidos.</summary>
        private void FiltrarModelos()
        {
            ModelosExistentes.Clear();
            if (JuegoSeleccionado is null) return;

            foreach (var modelo in _todosLosModelos.Where(m =>
                         m.Algoritmo == MetodoSeleccionado.Id && m.Juego == JuegoSeleccionado.Id))
                ModelosExistentes.Add(modelo);

            ModeloBase = ModelosExistentes.FirstOrDefault();
            AvisoModelos = ModelosExistentes.Count == 0
                ? $"No hay modelos de {MetodoSeleccionado.Nombre} entrenados en {JuegoSeleccionado.Nombre}."
                : string.Empty;
        }

        /// <summary>Carga los hiperparámetros del método y valores generales razonables para él.</summary>
        private void AlCambiarMetodo()
        {
            var definiciones = EsPpo ? CatalogoParametros.Ppo : CatalogoParametros.Dqn;

            Parametros.Clear();
            foreach (var definicion in definiciones)
                Parametros.Add(new ParametroViewModel(definicion));

            ParametrosBarrido.Clear();
            foreach (var parametro in Parametros.Where(p => p.EsNumero))
                ParametrosBarrido.Add(parametro);
            ParametroBarrido = ParametrosBarrido.FirstOrDefault(p => p.Clave == "learning_rate");

            // Valores de los configs del proyecto (dqn_impala_10niveles.yaml / ppo_ilimitados.yaml)
            PasosTotales = EsPpo ? 25_000_000 : 400_000;
            NumNiveles = EsPpo ? 0 : 10;
            NombreExperimento = EsPpo ? "ppo_nuevo" : "dqn_nuevo";

            FiltrarModelos();

            OnPropertyChanged(nameof(EsPpo));
            OnPropertyChanged(nameof(DescripcionMetodo));
            OnPropertyChanged(nameof(TituloParametros));
        }

        // ---------- Lanzar, seguir y detener ----------

        private void Entrenar()
        {
            Dictionary<string, object?> config;
            try
            {
                config = CrearConfig();
            }
            catch (ArgumentException ex)
            {
                Mensaje = ex.Message;
                return;
            }

            var experimento = (string)config["experiment"]!;
            string rutaConfig;
            try
            {
                // El config se guarda en los datos de la app, no en el proyecto (entrenar.py guarda una copia en results/)
                var carpeta = Path.Combine(Preferencias.CarpetaDatos, "entrenamientos");
                Directory.CreateDirectory(carpeta);
                rutaConfig = Path.Combine(carpeta, $"{experimento}_{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.WriteAllText(rutaConfig, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));

                var sesion = _python.CrearSesionEntrenamiento(rutaConfig);
                sesion.EsperaAlCerrarMs = 60_000;   // al detener, tiempo para guardar el modelo
                sesion.EventoRecibido += evento => HiloInterfaz.Ejecutar(() => AlRecibirEvento(evento));
                sesion.Terminada += resultado => HiloInterfaz.Ejecutar(() => AlTerminar(resultado));
                _finRecibido = false;
                _deteniendo = false;
                Progreso.Reiniciar(experimento);
                sesion.Iniciar();
                _sesion = sesion;
            }
            catch (Exception ex)
            {
                Mensaje = $"No se pudo lanzar el entrenamiento: {ex.Message}";
                return;
            }

            Entrenando = true;
            Mensaje = $"Entrenando {experimento}. El progreso, en la pestaña En marcha.";
            Progreso.Anotar($"Configuración: {rutaConfig}");
            PestanaSeleccionada = 1;
        }

        private void Detener()
        {
            if (_sesion is null) return;
            _deteniendo = true;
            CommandManager.InvalidateRequerySuggested();
            Progreso.Fase = "Deteniendo: guardando el modelo...";
            Progreso.Anotar("Detener pedido");
            _sesion.Detener();
        }

        /// <summary>Para el entrenamiento al cerrar la app (se guarda el modelo tal como esté).</summary>
        public void DetenerAlSalir() => _sesion?.Detener();

        private void AlRecibirEvento(EventoJuego evento)
        {
            if (evento.Tipo == "fin")
                _finRecibido = true;
            Progreso.Procesar(evento);
            if (evento.Tipo == "inicio")
                CommandManager.InvalidateRequerySuggested();   // ya se puede abrir la carpeta
        }

        private void AlTerminar(ResultadoPython resultado)
        {
            _sesion = null;
            Entrenando = false;
            _deteniendo = false;

            if (!_finRecibido)
            {
                var error = Texto.UltimaLinea(resultado.Errores);
                Progreso.Fase = string.IsNullOrWhiteSpace(error)
                    ? $"El entrenamiento se ha cerrado sin terminar (código {resultado.CodigoSalida})"
                    : $"Error: {error}";
                Progreso.Anotar(Progreso.Fase);
                Mensaje = Progreso.Fase;
            }
            else
            {
                Mensaje = Progreso.Fase;
            }

            // Los modelos nuevos aparecen en Test, en «Continuar modelo» y en Resultados
            RecargarModelos();
            _alTerminar();
        }

        private void AbrirCarpetaResultados()
        {
            try
            {
                _dialogos.AbrirCarpeta(Progreso.Carpeta);
            }
            catch (Exception ex)
            {
                Progreso.Anotar($"No se pudo abrir la carpeta: {ex.Message}");
            }
        }

        // ---------- config.json ----------

        /// <summary>
        /// Configuración con las mismas claves que los YAML del proyecto. Lanza ArgumentException
        /// con un mensaje para el usuario si alguna opción no es válida.
        /// </summary>
        private Dictionary<string, object?> CrearConfig()
        {
            if (JuegoSeleccionado is null)
                throw new ArgumentException("Elige un juego.");

            var experimento = Regex.Replace(NombreExperimento.Trim(), @"[^A-Za-z0-9_\-]", "_");
            if (experimento.Length == 0)
                throw new ArgumentException("Escribe un nombre para el experimento.");
            if (PasosTotales <= 0)
                throw new ArgumentException("Los pasos totales tienen que ser más de 0.");
            if (NumSemillas <= 0)
                throw new ArgumentException("Hace falta al menos una semilla.");
            if (NumNiveles < 0 || NivelInicial < 0)
                throw new ArgumentException("El número de niveles y el nivel inicial no pueden ser negativos.");
            if (EpisodiosEvaluacion <= 0)
                throw new ArgumentException("Los episodios de evaluación tienen que ser más de 0.");
            if (EsPpo && NumEntornos <= 0)
                throw new ArgumentException("Hace falta al menos un entorno en paralelo.");
            if (ContinuarModelo && ModeloBase is null)
                throw new ArgumentException("Elige el modelo que quieres continuar.");

            var parametros = new Dictionary<string, object?>();
            foreach (var p in Parametros)
            {
                parametros[p.Clave] = p.EsBooleano ? p.ValorBool
                    : p.EsNumero ? LeerNumero(p.Valor, p.Nombre)
                    : p.Valor;
            }

            var niveles = new Dictionary<string, object?> { ["start_level"] = NivelInicial, ["num_levels"] = NumNiveles };
            var train = new Dictionary<string, object?>
            {
                ["total_steps"] = PasosTotales,
                ["levels"] = niveles,
                ["init_model"] = ContinuarModelo ? ModeloBase!.RutaModelo : null,
            };
            if (EsPpo)
                train["num_envs"] = NumEntornos;

            var evaluacion = new Dictionary<string, object?>
            {
                ["episodes"] = EpisodiosEvaluacion,
                // Con niveles ilimitados se evalúa en los 200 primeros, como ppo_ilimitados.yaml
                ["train_levels"] = NumNiveles > 0 ? niveles
                    : new Dictionary<string, object?> { ["start_level"] = 0, ["num_levels"] = 200 },
                ["test_levels"] = new Dictionary<string, object?> { ["start_level"] = 0, ["num_levels"] = 0 },
            };
            if (EsPpo)
                evaluacion["policies"] = new[] { "sample", "greedy" };
            else
                evaluacion["epsilons"] = new[] { 0.0, 0.05 };

            var config = new Dictionary<string, object?>
            {
                ["experiment"] = experimento,
                ["agent"] = new Dictionary<string, object?> { ["type"] = MetodoSeleccionado.Id, ["params"] = parametros },
                ["env"] = new Dictionary<string, object?> { ["env_name"] = JuegoSeleccionado.Id, ["distribution_mode"] = Dificultad },
                ["train"] = train,
                ["seeds"] = Enumerable.Range(SemillaInicial, NumSemillas).ToArray(),
                ["eval"] = evaluacion,
            };

            if (HacerBarrido)
            {
                if (ParametroBarrido is null)
                    throw new ArgumentException("Elige el parámetro del barrido.");
                // Separados por comas (decimales con punto): "0.0001, 0.0003, 0.001"
                var valores = ValoresBarrido.Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => LeerNumero(t, ParametroBarrido.Nombre))
                    .ToArray();
                if (valores.Length == 0)
                    throw new ArgumentException("Escribe al menos un valor para el barrido, separados por comas.");
                config["sweep"] = new Dictionary<string, object?> { [ParametroBarrido.Clave] = valores };
            }

            return config;
        }

        /// <summary>"0.0005" → 0.0005; "1e-4" → 0.0001; "256" → 256 (entero). ArgumentException si no es un número.</summary>
        private static object LeerNumero(string texto, string nombre)
        {
            var t = texto.Trim();
            if (long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entero))
                return entero;
            if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var real)
                && !double.IsNaN(real) && !double.IsInfinity(real))
                return real;
            throw new ArgumentException($"«{texto}» no es un número válido ({nombre}).");
        }

        // ---------- Preferencias (se recuerdan entre sesiones) ----------

        /// <summary>Vuelve a buscar los modelos (p. ej. tras cambiar la carpeta del proyecto en Ajustes).</summary>
        public void RecargarModelos()
        {
            _todosLosModelos = _modelos.Buscar().ToList();
            FiltrarModelos();
        }

        public void AplicarPreferencias(PreferenciasEntrenar p)
        {
            // El método primero: al cambiarlo se ponen sus valores por defecto (pasos, niveles...)
            MetodoSeleccionado = Metodos.FirstOrDefault(o => o.Id == p.Metodo) ?? MetodoSeleccionado;
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == p.Juego) ?? JuegoSeleccionado;
            if (p.Dificultad is not null && Dificultades.Contains(p.Dificultad)) Dificultad = p.Dificultad;
            if (p.NivelInicial is int nivelInicial) NivelInicial = nivelInicial;
            if (p.NumNiveles is int numNiveles && numNiveles >= 0) NumNiveles = numNiveles;
            if (p.Pasos is long pasos && pasos > 0) PasosTotales = pasos;
            if (p.Entornos is int entornos && entornos > 0) NumEntornos = entornos;
            if (p.Semillas is int semillas && semillas > 0) NumSemillas = semillas;
            if (p.SemillaInicial is int semillaInicial) SemillaInicial = semillaInicial;
            if (p.EpisodiosEvaluacion is int episodios && episodios > 0) EpisodiosEvaluacion = episodios;
        }

        public PreferenciasEntrenar ExportarPreferencias() => new()
        {
            Metodo = MetodoSeleccionado.Id,
            Juego = JuegoSeleccionado?.Id,
            Dificultad = Dificultad,
            NivelInicial = NivelInicial,
            NumNiveles = NumNiveles,
            Pasos = PasosTotales,
            Entornos = NumEntornos,
            Semillas = NumSemillas,
            SemillaInicial = SemillaInicial,
            EpisodiosEvaluacion = EpisodiosEvaluacion,
        };
    }
}
