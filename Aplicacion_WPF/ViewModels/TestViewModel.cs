using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Pantalla "Test": elegir un modelo entrenado del proyecto de Python y verlo jugar.
    /// Python carga el agente (Backend/procgen_test.py, igual que maze_dqn_test.py y maze_ppo_test.py)
    /// y envía las imágenes y el resultado de cada episodio.
    /// </summary>
    public class TestViewModel : ViewModelBase
    {
        private readonly IServicioDialogos _dialogos;
        private readonly IServicioPython _python;
        private readonly IServicioModelos _modelos;

        private List<ModeloEntrenado> _todosLosModelos = new();
        private ISesionJuego? _sesion;
        private bool _detenidoPorUsuario;

        public IReadOnlyList<JuegoProcgen> Juegos { get; } = CatalogoJuegos.Todos;

        /// <summary>Niveles de evaluación del config.json de la ejecución (eval.train_levels / eval.test_levels).</summary>
        public IReadOnlyList<Opcion> OpcionesNiveles { get; } = new[]
        {
            new Opcion("train", "Niveles de entrenamiento"),
            new Opcion("test", "Niveles nuevos (test)"),
            new Opcion("nivel", "Un nivel concreto"),
        };

        /// <summary>Modelos del juego seleccionado.</summary>
        public ObservableCollection<ModeloEntrenado> Modelos { get; } = new();

        /// <summary>Políticas posibles según el algoritmo del modelo.</summary>
        public ObservableCollection<Opcion> Politicas { get; } = new();

        public ObservableCollection<ResultadoEpisodio> Resultados { get; } = new();

        public ReceptorImagenes Visor { get; } = new();

        /// <summary>Panel con lo que piensa el agente en cada paso (valores Q o probabilidades).</summary>
        public PensamientoViewModel Pensamiento { get; } = new();

        /// <summary>Marcador encima del juego.</summary>
        public MarcadorViewModel Marcador { get; } = new();

        /// <summary>Imagen de 64x64 que recibe la red.</summary>
        public ReceptorImagenes VisorRed { get; } = new();

        /// <summary>Gráfica del valor del estado a lo largo del episodio.</summary>
        public ValorViewModel Valor { get; } = new();

        /// <summary>Últimas acciones, choques y vueltas atrás.</summary>
        public HistorialViewModel Historial { get; } = new();

        // ---------- Visualizaciones opcionales (todas desactivadas por defecto) ----------

        private bool _mostrarPensamiento;
        /// <summary>Panel "Lo que piensa": valores Q o probabilidades de cada acción.</summary>
        public bool MostrarPensamiento
        {
            get => _mostrarPensamiento;
            set { if (SetProperty(ref _mostrarPensamiento, value)) OnPropertyChanged(nameof(HayPanelLateral)); }
        }

        private bool _mostrarRed;
        /// <summary>Panel "Lo que ve la red": la imagen de 64x64.</summary>
        public bool MostrarRed
        {
            get => _mostrarRed;
            set { if (SetProperty(ref _mostrarRed, value)) OnPropertyChanged(nameof(HayPanelLateral)); }
        }

        private bool _mostrarSeguridad;
        /// <summary>Panel "Seguridad": confianza de la decisión y aviso de duda.</summary>
        public bool MostrarSeguridad
        {
            get => _mostrarSeguridad;
            set { if (SetProperty(ref _mostrarSeguridad, value)) OnPropertyChanged(nameof(HayPanelLateral)); }
        }

        private bool _frenarEnDudas;
        /// <summary>Pausa breve en cada decisión dudosa (se aplica también con el test en marcha).</summary>
        public bool FrenarEnDudas
        {
            get => _frenarEnDudas;
            set
            {
                if (SetProperty(ref _frenarEnDudas, value))
                    _sesion?.EnviarOpcion("frenar", value ? "1" : "0");
            }
        }

        private bool _mostrarHistorial;
        /// <summary>Panel "Historial": últimas 20 acciones, choques y vueltas atrás.</summary>
        public bool MostrarHistorial
        {
            get => _mostrarHistorial;
            set { if (SetProperty(ref _mostrarHistorial, value)) OnPropertyChanged(nameof(HayPanelLateral)); }
        }

        private bool _mostrarValor;
        /// <summary>Gráfica del valor bajo el juego.</summary>
        public bool MostrarValor
        {
            get => _mostrarValor;
            set => SetProperty(ref _mostrarValor, value);
        }

        // ---------- Grabar GIF ----------

        private bool _grabarGif;
        /// <summary>
        /// Guarda el test en GIF: en CarpetaGrabaciones se crea una carpeta con la fecha y la hora del test,
        /// con un GIF de todos los episodios, otro por episodio e info.json (Backend/grabador_gif.py).
        /// </summary>
        public bool GrabarGif
        {
            get => _grabarGif;
            set => SetProperty(ref _grabarGif, value);
        }

        private string _carpetaGrabaciones = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ProcMaze Lab", "Grabaciones");
        /// <summary>Carpeta donde se crean las carpetas de cada test grabado.</summary>
        public string CarpetaGrabaciones
        {
            get => _carpetaGrabaciones;
            set => SetProperty(ref _carpetaGrabaciones, value);
        }

        private string? _ultimaGrabacion;
        /// <summary>Carpeta del último test grabado (la que abre «Abrir carpeta»).</summary>
        public string? UltimaGrabacion
        {
            get => _ultimaGrabacion;
            private set
            {
                if (SetProperty(ref _ultimaGrabacion, value))
                    OnPropertyChanged(nameof(TextoAbrirCarpeta));
            }
        }

        /// <summary>Indica qué abrirá el botón: el último test grabado o, si no hay, la carpeta de grabaciones.</summary>
        public string TextoAbrirCarpeta => UltimaGrabacion is not null
            ? $"Abre {UltimaGrabacion}"
            : $"Abre {CarpetaGrabaciones}";

        private string _estadoGrabacion = string.Empty;
        /// <summary>Qué se ha guardado ya (debajo del estado del test).</summary>
        public string EstadoGrabacion
        {
            get => _estadoGrabacion;
            set => SetProperty(ref _estadoGrabacion, value);
        }

        private int _gifsGuardados;
        private bool _grabandoEsteTest;
        private bool _gifGeneralGuardado;

        /// <summary>La columna derecha solo ocupa sitio si hay algún panel activado.</summary>
        public bool HayPanelLateral => MostrarPensamiento || MostrarRed || MostrarSeguridad || MostrarHistorial;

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

        private ModeloEntrenado? _modeloSeleccionado;
        public ModeloEntrenado? ModeloSeleccionado
        {
            get => _modeloSeleccionado;
            set
            {
                if (SetProperty(ref _modeloSeleccionado, value))
                    ActualizarPoliticas();
            }
        }

        private Opcion? _politicaSeleccionada;
        public Opcion? PoliticaSeleccionada
        {
            get => _politicaSeleccionada;
            set => SetProperty(ref _politicaSeleccionada, value);
        }

        private Opcion _nivelesSeleccionados;
        public Opcion NivelesSeleccionados
        {
            get => _nivelesSeleccionados;
            set
            {
                if (SetProperty(ref _nivelesSeleccionados, value))
                    OnPropertyChanged(nameof(EsNivelConcreto));
            }
        }

        /// <summary>true si se juega siempre el mismo nivel (se muestra el campo de la semilla).</summary>
        public bool EsNivelConcreto => NivelesSeleccionados?.Id == "nivel";

        private int _semillaNivel;
        /// <summary>Semilla del nivel de Procgen que se repite en todos los episodios.</summary>
        public int SemillaNivel
        {
            get => _semillaNivel;
            set => SetProperty(ref _semillaNivel, value);
        }

        private ResultadoEpisodio? _resultadoSeleccionado;
        /// <summary>Fila elegida en la tabla de episodios (para repetir su nivel).</summary>
        public ResultadoEpisodio? ResultadoSeleccionado
        {
            get => _resultadoSeleccionado;
            set => SetProperty(ref _resultadoSeleccionado, value);
        }

        private int _numEpisodios = 10;
        public int NumEpisodios
        {
            get => _numEpisodios;
            set => SetProperty(ref _numEpisodios, value);
        }

        private int _fps = 10;
        /// <summary>Pasos por segundo con los que se ve jugar al agente.</summary>
        public int Fps
        {
            get => _fps;
            set => SetProperty(ref _fps, value);
        }

        private bool _probando;
        public bool Probando
        {
            get => _probando;
            private set
            {
                if (SetProperty(ref _probando, value))
                {
                    OnPropertyChanged(nameof(Libre));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        /// <summary>Lo contrario de Probando: las opciones solo se pueden cambiar si no hay un test en marcha.</summary>
        public bool Libre => !Probando;

        private string _estado = string.Empty;
        public string Estado
        {
            get => _estado;
            set => SetProperty(ref _estado, value);
        }

        private string _resumen = string.Empty;
        public string Resumen
        {
            get => _resumen;
            set => SetProperty(ref _resumen, value);
        }

        public ICommand ProbarCommand { get; }
        public ICommand DetenerCommand { get; }
        public ICommand ExaminarCommand { get; }
        public ICommand RecargarCommand { get; }
        public ICommand RepetirNivelCommand { get; }
        public ICommand CambiarCarpetaGrabacionesCommand { get; }
        public ICommand AbrirCarpetaGrabacionCommand { get; }

        public TestViewModel(IServicioDialogos dialogos, IServicioPython python, IServicioModelos modelos)
        {
            _dialogos = dialogos;
            _python = python;
            _modelos = modelos;
            _nivelesSeleccionados = OpcionesNiveles[0];

            ProbarCommand = new RelayCommand(_ => Probar(), _ => PuedeProbar());
            DetenerCommand = new RelayCommand(_ => Detener(), _ => Probando);
            ExaminarCommand = new RelayCommand(_ => Examinar(), _ => Libre);
            RecargarCommand = new RelayCommand(_ => Recargar(), _ => Libre);
            RepetirNivelCommand = new RelayCommand(_ => RepetirNivel(), _ => PuedeProbar() && ResultadoSeleccionado is not null);
            CambiarCarpetaGrabacionesCommand = new RelayCommand(_ => CambiarCarpetaGrabaciones(), _ => Libre);
            // Siempre disponible: también durante el test y después de detenerlo
            AbrirCarpetaGrabacionCommand = new RelayCommand(_ => AbrirCarpetaGrabacion());

            Recargar();
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == "maze");
        }

        // ---------- Modelos ----------

        private void Recargar()
        {
            _todosLosModelos = _modelos.Buscar().ToList();
            FiltrarModelos();
        }

        private void FiltrarModelos()
        {
            Modelos.Clear();
            if (JuegoSeleccionado is null) return;

            foreach (var modelo in _todosLosModelos.Where(m => m.Juego == JuegoSeleccionado.Id))
                Modelos.Add(modelo);

            ModeloSeleccionado = Modelos.FirstOrDefault();

            Estado = Modelos.Count > 0
                ? $"{Modelos.Count} modelos entrenados de {JuegoSeleccionado.Nombre}."
                : $"No hay modelos entrenados de {JuegoSeleccionado.Nombre} en {_modelos.CarpetaResultados}.";
        }

        private void ActualizarPoliticas()
        {
            Politicas.Clear();
            switch (ModeloSeleccionado?.Algoritmo)
            {
                case "dqn":   // como --epsilon de maze_dqn_test.py
                    Politicas.Add(new Opcion("voraz", "Voraz (ε = 0)"));
                    Politicas.Add(new Opcion("epsilon", "ε-voraz (ε = 0,05)"));
                    break;
                case "ppo":   // como --greedy de maze_ppo_test.py
                    Politicas.Add(new Opcion("sortear", "Sortear con π"));
                    Politicas.Add(new Opcion("probable", "Acción más probable"));
                    break;
            }
            PoliticaSeleccionada = Politicas.FirstOrDefault();
        }

        /// <summary>Para elegir un .pt que no está en results/ del proyecto (necesita su config.json).</summary>
        private void Examinar()
        {
            var ruta = _dialogos.SeleccionarArchivo("Selecciona el modelo entrenado", "Modelos de PyTorch (*.pt)|*.pt");
            if (ruta is null) return;

            var modelo = ModeloEntrenado.DesdeArchivo(ruta);
            if (modelo is null)
            {
                Estado = "Ese modelo no tiene config.json: debe estar en results/<experimento>/<fecha>/models/.";
                return;
            }

            if (!_todosLosModelos.Any(m => m.RutaModelo == modelo.RutaModelo))
                _todosLosModelos.Add(modelo);

            // Cambiar al juego del modelo (esto vuelve a filtrar la lista) y seleccionarlo
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == modelo.Juego) ?? JuegoSeleccionado;
            FiltrarModelos();
            ModeloSeleccionado = Modelos.FirstOrDefault(m => m.RutaModelo == modelo.RutaModelo);
        }

        // ---------- Test ----------

        /// <summary>Vuelve a probar el nivel de la fila elegida en la tabla (para ver dónde acierta o falla).</summary>
        private void RepetirNivel()
        {
            if (ResultadoSeleccionado is null) return;
            SemillaNivel = (int)ResultadoSeleccionado.Nivel;
            NivelesSeleccionados = OpcionesNiveles.First(o => o.Id == "nivel");
            Probar();
        }

        private bool PuedeProbar() =>
            !Probando && ModeloSeleccionado is not null && PoliticaSeleccionada is not null && NumEpisodios > 0;

        private void Probar()
        {
            if (!_python.PythonDisponible)
            {
                Estado = $"No se encuentra Python en {_python.RutaPython}. Revisa config.json.";
                return;
            }

            var modelo = ModeloSeleccionado!;
            _detenidoPorUsuario = false;
            Resultados.Clear();
            Resumen = string.Empty;
            Pensamiento.Limpiar();
            Valor.Limpiar();
            Historial.Limpiar();

            try
            {
                int? nivel = EsNivelConcreto ? SemillaNivel : null;

                // Una carpeta por test con la fecha y la hora: 2026-12-14_12-05-33
                string? carpeta = null;
                if (GrabarGif)
                {
                    carpeta = Path.Combine(CarpetaGrabaciones, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
                    Directory.CreateDirectory(carpeta);
                    UltimaGrabacion = carpeta;
                    _gifsGuardados = 0;
                    _gifGeneralGuardado = false;
                    EstadoGrabacion = $"Grabando en {carpeta}";
                }
                else
                {
                    EstadoGrabacion = string.Empty;
                }

                var sesion = _python.CrearSesionTest(modelo.RutaModelo, EsNivelConcreto ? "train" : NivelesSeleccionados.Id,
                                                     NumEpisodios, Fps, PoliticaSeleccionada!.Id, nivel, carpeta);
                _grabandoEsteTest = carpeta is not null;
                if (carpeta is not null)
                    sesion.EsperaAlCerrarMs = 120_000;   // al detener, tiempo para guardar el GIF general
                sesion.ImagenRecibida += Visor.Recibir;
                sesion.ObservacionRecibida += VisorRed.Recibir;
                sesion.EventoRecibido += evento => HiloInterfaz.Ejecutar(() => AlRecibirEvento(evento));
                sesion.Terminada += resultado => HiloInterfaz.Ejecutar(() => AlTerminar(resultado));
                sesion.Iniciar();
                _sesion = sesion;
                if (FrenarEnDudas)
                    sesion.EnviarOpcion("frenar", "1");
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo lanzar el test: {ex.Message}";
                return;
            }

            Probando = true;
            Marcador.Reiniciar();
            Estado = "Cargando el modelo (PyTorch tarda unos segundos)...";
        }

        /// <summary>Termina el test en curso (también lo usa MainViewModel al cambiar de pantalla).</summary>
        public void Detener()
        {
            if (_sesion is null) return;
            _detenidoPorUsuario = true;
            if (GrabarGif)
                EstadoGrabacion = "Deteniendo: guardando los GIF de lo grabado...";
            _sesion.Detener();
        }

        private void AlRecibirEvento(EventoJuego evento)
        {
            switch (evento.Tipo)
            {
                case "listo":
                    Estado = $"{ModeloSeleccionado?.NombreAlgoritmo} con red {evento.Red} jugando en {evento.Dispositivo}.";
                    Pensamiento.Configurar(evento.Algoritmo, evento.Acciones, PoliticaSeleccionada?.Id ?? "");
                    Valor.Configurar(evento.Algoritmo);
                    Historial.Configurar(evento.Acciones);
                    break;

                case "decision":
                    Pensamiento.Actualizar(evento);
                    Valor.Agregar(evento);
                    Historial.Agregar(evento);
                    break;

                case "paso":
                    Marcador.Paso(evento.Episodio, evento.Pasos, evento.Recompensa);
                    Historial.Paso(evento.Choque);
                    break;

                case "episodio":
                    Marcador.FinEpisodio(evento.Exito, evento.Recompensa, evento.Pasos);
                    Valor.FinEpisodio();
                    Historial.FinEpisodio();
                    Resultados.Add(new ResultadoEpisodio(evento.N, evento.Nivel, evento.Pasos, evento.Recompensa, evento.Exito));
                    Estado = $"Episodio {evento.N} de {NumEpisodios} terminado.";
                    break;

                case "gif":
                    if (evento.General && evento.Ruta.Length == 0)
                        EstadoGrabacion = $"Guardando el GIF con todos los episodios... ({_gifsGuardados} episodios ya guardados)";
                    else if (evento.General)
                    {
                        _gifGeneralGuardado = true;
                        EstadoGrabacion = $"GIF guardados: todos los episodios + {_gifsGuardados} episodios, en {UltimaGrabacion}";
                    }
                    else
                    {
                        _gifsGuardados++;
                        EstadoGrabacion = $"Grabando en {UltimaGrabacion} · {_gifsGuardados} episodios guardados";
                    }
                    break;

                case "resumen":
                    if (evento.Episodios > 0)
                    {
                        double tasa = (double)evento.Exitos / evento.Episodios;
                        Resumen = $"Éxito {evento.Exitos}/{evento.Episodios} ({tasa:P0}) · " +
                                  $"pasos medios {evento.PasosMedios:0}" +
                                  (evento.Exitos > 0 ? $" · pasos medios en los éxitos {evento.PasosMediosExito:0}" : "");
                    }
                    break;
            }
        }

        // ---------- Grabaciones ----------

        private void CambiarCarpetaGrabaciones()
        {
            var carpeta = _dialogos.SeleccionarCarpeta("Carpeta donde guardar las grabaciones", CarpetaGrabaciones);
            if (carpeta is null) return;
            CarpetaGrabaciones = carpeta;
            OnPropertyChanged(nameof(TextoAbrirCarpeta));
        }

        /// <summary>Abre la carpeta del último test grabado o, si aún no hay ninguno, la de grabaciones.</summary>
        private void AbrirCarpetaGrabacion()
        {
            try
            {
                _dialogos.AbrirCarpeta(UltimaGrabacion is not null && Directory.Exists(UltimaGrabacion)
                    ? UltimaGrabacion
                    : CarpetaGrabaciones);
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo abrir la carpeta: {ex.Message}";
            }
        }

        private void AlTerminar(ResultadoPython resultado)
        {
            _sesion = null;
            Probando = false;

            // Si se ha cerrado antes de guardar el GIF general, dejar claro qué se ha guardado
            if (_grabandoEsteTest && !_gifGeneralGuardado)
                EstadoGrabacion = _gifsGuardados > 0
                    ? $"Grabación incompleta: {_gifsGuardados} episodios guardados en {UltimaGrabacion}"
                    : $"No se ha guardado ningún GIF en {UltimaGrabacion}";
            _grabandoEsteTest = false;

            if (_detenidoPorUsuario)
                Estado = "Test detenido.";
            else if (resultado.Correcto)
                Estado = "Test terminado.";
            else
                Estado = $"El test se ha cerrado con un error: {Texto.UltimaLinea(resultado.Errores)}";
        }

        // ---------- Preferencias (se recuerdan entre sesiones) ----------

        /// <summary>Vuelve a buscar los modelos (p. ej. tras cambiar la carpeta del proyecto en Ajustes).</summary>
        public void RecargarModelos() => Recargar();

        public void AplicarPreferencias(PreferenciasTest p)
        {
            // Primero el juego (filtra los modelos), luego el modelo (rellena las políticas) y luego la política
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == p.Juego) ?? JuegoSeleccionado;
            ModeloSeleccionado = Modelos.FirstOrDefault(m => m.RutaModelo == p.Modelo) ?? ModeloSeleccionado;
            PoliticaSeleccionada = Politicas.FirstOrDefault(o => o.Id == p.Politica) ?? PoliticaSeleccionada;
            NivelesSeleccionados = OpcionesNiveles.FirstOrDefault(o => o.Id == p.Niveles) ?? NivelesSeleccionados;
            if (p.Semilla is int semilla) SemillaNivel = semilla;
            if (p.Episodios is int episodios && episodios > 0) NumEpisodios = episodios;
            if (p.Fps is int fps && fps > 0) Fps = fps;
            if (p.Pensamiento is bool pensamiento) MostrarPensamiento = pensamiento;
            if (p.Red is bool red) MostrarRed = red;
            if (p.Valor is bool valor) MostrarValor = valor;
            if (p.Seguridad is bool seguridad) MostrarSeguridad = seguridad;
            if (p.Frenar is bool frenar) FrenarEnDudas = frenar;
            if (p.Historial is bool historial) MostrarHistorial = historial;
            if (p.GrabarGif is bool grabar) GrabarGif = grabar;
            if (!string.IsNullOrWhiteSpace(p.CarpetaGrabaciones))
            {
                CarpetaGrabaciones = p.CarpetaGrabaciones;
                OnPropertyChanged(nameof(TextoAbrirCarpeta));
            }
        }

        public PreferenciasTest ExportarPreferencias() => new()
        {
            Juego = JuegoSeleccionado?.Id,
            Modelo = ModeloSeleccionado?.RutaModelo,
            Niveles = NivelesSeleccionados?.Id,
            Semilla = SemillaNivel,
            Politica = PoliticaSeleccionada?.Id,
            Episodios = NumEpisodios,
            Fps = Fps,
            Pensamiento = MostrarPensamiento,
            Red = MostrarRed,
            Valor = MostrarValor,
            Seguridad = MostrarSeguridad,
            Frenar = FrenarEnDudas,
            Historial = MostrarHistorial,
            GrabarGif = GrabarGif,
            CarpetaGrabaciones = CarpetaGrabaciones,
        };
    }
}
