using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Una línea del resultado de «Comprobar entorno» (Backend/comprobar_entorno.py).</summary>
    public class Comprobacion
    {
        public string Nombre { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;    // ok, aviso o error
        public string Detalle { get; set; } = string.Empty;

        public string Icono => Estado switch { "ok" => "✓", "aviso" => "!", _ => "✗" };
        public bool EsOk => Estado == "ok";
        public bool EsAviso => Estado == "aviso";
        public bool EsError => Estado != "ok" && Estado != "aviso";
    }

    /// <summary>
    /// Pantalla "Ajustes": rutas del entorno de Python (config.json) y comprobación de que todo funciona.
    /// Las opciones de las demás pantallas se recuerdan solas (Preferencias); aquí solo se informa de ello.
    /// </summary>
    public class AjustesViewModel : ViewModelBase
    {
        private readonly ConfiguracionBackend _config;
        private readonly IServicioPython _python;
        private readonly IServicioDialogos _dialogos;
        private readonly Action _alGuardar;

        private static readonly JsonSerializerOptions OpcionesJson = new() { PropertyNameCaseInsensitive = true };

        private string _rutaPython;
        /// <summary>python.exe del entorno virtual con procgen, torch, etc.</summary>
        public string RutaPython
        {
            get => _rutaPython;
            set { if (SetProperty(ref _rutaPython, value)) OnPropertyChanged(nameof(HayCambios)); }
        }

        private string _carpetaProyecto;
        /// <summary>Carpeta del proyecto de Python (con envs/, agents/ y results/).</summary>
        public string CarpetaProyecto
        {
            get => _carpetaProyecto;
            set { if (SetProperty(ref _carpetaProyecto, value)) OnPropertyChanged(nameof(HayCambios)); }
        }

        /// <summary>El formulario tiene cambios sin guardar.</summary>
        public bool HayCambios => RutaPython != _config.RutaPython || CarpetaProyecto != _config.CarpetaProyecto;

        public ObservableCollection<Comprobacion> Comprobaciones { get; } = new();

        private bool _comprobando;
        public bool Comprobando
        {
            get => _comprobando;
            private set
            {
                if (SetProperty(ref _comprobando, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        private string _estado = string.Empty;
        public string Estado
        {
            get => _estado;
            set => SetProperty(ref _estado, value);
        }

        private string _resumenComprobacion = "Pulsa «Comprobar entorno» para revisar Python, Procgen y PyTorch.";
        public string ResumenComprobacion
        {
            get => _resumenComprobacion;
            set => SetProperty(ref _resumenComprobacion, value);
        }

        /// <summary>Dónde se guardan las opciones recordadas de las pantallas.</summary>
        public string RutaPreferencias => Preferencias.RutaArchivo;

        public ICommand ExaminarPythonCommand { get; }
        public ICommand ExaminarProyectoCommand { get; }
        public ICommand GuardarCommand { get; }
        public ICommand DeshacerCommand { get; }
        public ICommand PorDefectoCommand { get; }
        public ICommand ComprobarCommand { get; }
        public ICommand AbrirCarpetaDatosCommand { get; }

        /// <param name="alGuardar">Se llama tras guardar, para que las pantallas vuelvan a buscar modelos y resultados.</param>
        public AjustesViewModel(ConfiguracionBackend config, IServicioPython python, IServicioDialogos dialogos, Action alGuardar)
        {
            _config = config;
            _python = python;
            _dialogos = dialogos;
            _alGuardar = alGuardar;
            _rutaPython = config.RutaPython;
            _carpetaProyecto = config.CarpetaProyecto;

            ExaminarPythonCommand = new RelayCommand(_ => ExaminarPython(), _ => !Comprobando);
            ExaminarProyectoCommand = new RelayCommand(_ => ExaminarProyecto(), _ => !Comprobando);
            GuardarCommand = new RelayCommand(_ => Guardar(), _ => HayCambios && !Comprobando);
            DeshacerCommand = new RelayCommand(_ => Deshacer(), _ => HayCambios && !Comprobando);
            PorDefectoCommand = new RelayCommand(_ => PorDefecto(), _ => !Comprobando);
            ComprobarCommand = new RelayCommand(async _ => await Comprobar(), _ => !Comprobando);
            AbrirCarpetaDatosCommand = new RelayCommand(_ => AbrirCarpetaDatos());
        }

        private void ExaminarPython()
        {
            var ruta = _dialogos.SeleccionarArchivo("Selecciona python.exe del entorno virtual (.venv\\Scripts)",
                                                    "Python (python.exe)|python.exe|Ejecutables (*.exe)|*.exe");
            if (ruta is not null)
                RutaPython = ruta;
        }

        private void ExaminarProyecto()
        {
            var carpeta = _dialogos.SeleccionarCarpeta("Carpeta del proyecto de Python (proyecto-rl-procgen)", CarpetaProyecto);
            if (carpeta is null) return;
            CarpetaProyecto = carpeta;

            // Si la carpeta tiene un .venv y python.exe no se ha cambiado a mano, se propone el de ese .venv
            var pythonDelProyecto = Path.Combine(carpeta, ".venv", "Scripts", "python.exe");
            if (File.Exists(pythonDelProyecto) && !File.Exists(RutaPython))
                RutaPython = pythonDelProyecto;
        }

        private void Guardar()
        {
            _config.RutaPython = RutaPython.Trim();
            _config.CarpetaProyecto = CarpetaProyecto.Trim();
            _config.Guardar();
            RutaPython = _config.RutaPython;
            CarpetaProyecto = _config.CarpetaProyecto;
            OnPropertyChanged(nameof(HayCambios));
            _alGuardar();
            Estado = "Guardado. Test, Resultados y Entrenar ya usan las nuevas rutas.";
        }

        private void Deshacer()
        {
            RutaPython = _config.RutaPython;
            CarpetaProyecto = _config.CarpetaProyecto;
            Estado = "Cambios deshechos.";
        }

        private void PorDefecto()
        {
            var porDefecto = new ConfiguracionBackend();
            RutaPython = porDefecto.RutaPython;
            CarpetaProyecto = porDefecto.CarpetaProyecto;
            Estado = "Rutas por defecto puestas en el formulario: pulsa Guardar para usarlas.";
        }

        /// <summary>Comprueba las rutas del formulario (aunque no estén guardadas).</summary>
        private async System.Threading.Tasks.Task Comprobar()
        {
            Comprobaciones.Clear();
            if (!File.Exists(RutaPython))
            {
                Comprobaciones.Add(new Comprobacion { Nombre = "Python", Estado = "error", Detalle = $"No existe: {RutaPython}" });
                ResumenComprobacion = "No se encuentra python.exe: elige el del .venv del proyecto con «Examinar».";
                return;
            }

            Comprobando = true;
            ResumenComprobacion = "Comprobando... (importar PyTorch tarda unos segundos)";
            try
            {
                var resultado = await _python.ComprobarEntornoAsync(RutaPython, CarpetaProyecto);
                var lista = string.IsNullOrWhiteSpace(resultado.Salida)
                    ? null
                    : JsonSerializer.Deserialize<List<Comprobacion>>(resultado.Salida, OpcionesJson);

                if (lista is null)
                {
                    ResumenComprobacion = $"La comprobación no ha devuelto resultados: {Texto.UltimaLinea(resultado.Errores)}";
                    return;
                }

                foreach (var comprobacion in lista)
                    Comprobaciones.Add(comprobacion);

                int errores = lista.Count(c => c.EsError);
                int avisos = lista.Count(c => c.EsAviso);
                ResumenComprobacion = errores == 0 && avisos == 0
                    ? "Todo correcto: la app puede jugar, probar modelos y generar gráficas."
                    : $"{errores} errores y {avisos} avisos. Los errores impiden usar alguna pantalla; los avisos, no.";
            }
            catch (Exception ex)
            {
                ResumenComprobacion = $"No se pudo ejecutar Python: {ex.Message}";
            }
            finally
            {
                Comprobando = false;
            }
        }

        private void AbrirCarpetaDatos()
        {
            try
            {
                _dialogos.AbrirCarpeta(Preferencias.CarpetaDatos);
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo abrir la carpeta: {ex.Message}";
            }
        }
    }
}
