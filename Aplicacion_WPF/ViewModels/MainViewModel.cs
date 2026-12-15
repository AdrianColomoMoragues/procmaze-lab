using System;
using System.Windows;
using System.Windows.Input;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// ViewModel de la ventana principal: gestiona el menú y qué vista se muestra a la derecha.
    /// </summary>
    public class MainViewModel : ViewModelBase
    {
        // Se crean una sola vez para que cada pantalla conserve su estado al cambiar de opción
        private readonly JugarViewModel _jugarVM;
        private readonly TestViewModel _testVM;
        private readonly ResultadosViewModel _resultadosVM;
        private readonly EntrenarViewModel _entrenarVM;
        private readonly AjustesViewModel _ajustesVM;

        /// <summary>Opciones recordadas entre sesiones (%AppData%\ProcMaze Lab\preferencias.json).</summary>
        private readonly Preferencias _preferencias;

        /// <summary>Frases del texto amarillo inclinado del menú (una al azar en cada arranque).</summary>
        private static readonly string[] Frases =
        {
            "¡Con agentes de IA!",
            "¡Busca el queso!",
            "¡Ahora con IMPALA!",
            "¡Ahora con PPO!",
            "¡Explora o explota!",
            "¡ε-voraz!",
            "¡γ = 0,999!",
            "¡Recorta el ratio!",
            "¡Generaliza, no memorices!",
            "¡Bellman lo aprueba!",
            "¡Q(s, a) al máximo!",
            "¡Sin Stable-Baselines!",
            "¡16 juegos!",
            "¡Niveles infinitos!",
            "¡Recompensa = 10!",
            "¡Más semillas!",
            "¡100 % procedural!",
            "¡Hecho en la UMH!",
        };

        private readonly Random _azar = new();

        private string _frase = Frases[0];
        public string Frase
        {
            get => _frase;
            private set => SetProperty(ref _frase, value);
        }

        /// <summary>Clic en la frase: cambia a otra distinta.</summary>
        public ICommand OtraFraseCommand { get; }

        private ViewModelBase? _vistaActual;
        /// <summary>ViewModel de la pantalla que se ve en el panel derecho (null = ninguna).</summary>
        public ViewModelBase? VistaActual
        {
            get => _vistaActual;
            set
            {
                // Al salir de una pantalla se termina lo que estuviera ejecutando
                if (_vistaActual == _jugarVM && value != _jugarVM) _jugarVM.Detener();
                if (_vistaActual == _testVM && value != _testVM) _testVM.Detener();
                SetProperty(ref _vistaActual, value);
            }
        }

        public ICommand IrJugarCommand { get; }
        public ICommand IrTestCommand { get; }
        public ICommand IrResultadosCommand { get; }
        public ICommand IrEntrenarCommand { get; }
        public ICommand IrAjustesCommand { get; }
        public ICommand SalirCommand { get; }

        public MainViewModel(ConfiguracionBackend config, IServicioDialogos dialogos, IServicioPython python,
                             IServicioModelos modelos, IServicioResultados resultados)
        {
            _jugarVM = new JugarViewModel(python);
            _testVM = new TestViewModel(dialogos, python, modelos);
            _resultadosVM = new ResultadosViewModel(python, resultados, dialogos);
            _entrenarVM = new EntrenarViewModel(modelos, python, dialogos, AlCambiarRutas);
            _ajustesVM = new AjustesViewModel(config, python, dialogos, AlCambiarRutas);

            _preferencias = Preferencias.Cargar();
            AplicarPreferencias();

            IrJugarCommand = new RelayCommand(_ => VistaActual = _jugarVM);
            IrTestCommand = new RelayCommand(_ => VistaActual = _testVM);
            IrResultadosCommand = new RelayCommand(_ => VistaActual = _resultadosVM);
            IrEntrenarCommand = new RelayCommand(_ => VistaActual = _entrenarVM);
            IrAjustesCommand = new RelayCommand(_ => VistaActual = _ajustesVM);
            OtraFraseCommand = new RelayCommand(_ => CambiarFrase());
            CambiarFrase();

            SalirCommand = new RelayCommand(_ =>
            {
                _jugarVM.Detener();
                _testVM.Detener();
                Application.Current.Shutdown();   // MainWindow guarda las preferencias al cerrarse
            });
        }

        // ---------- Preferencias ----------

        /// <summary>Pone en cada pantalla las opciones de la última sesión.</summary>
        private void AplicarPreferencias()
        {
            Sonidos.Instancia.Activado = _preferencias.Sonido;
            _jugarVM.AplicarPreferencias(_preferencias.Jugar);
            _testVM.AplicarPreferencias(_preferencias.Test);
            _resultadosVM.AplicarPreferencias(_preferencias.Resultados);
            _entrenarVM.AplicarPreferencias(_preferencias.Entrenar);
        }

        /// <summary>
        /// Al cerrar la app: un entrenamiento en marcha se detiene guardando el modelo tal como esté
        /// (Python termina de guardarlo aunque la ventana ya se haya cerrado).
        /// </summary>
        public void AlCerrar()
        {
            _entrenarVM.DetenerAlSalir();
            GuardarPreferencias();
        }

        /// <summary>Guarda las opciones actuales de todas las pantallas (lo llama MainWindow al cerrarse).</summary>
        public void GuardarPreferencias()
        {
            _preferencias.Sonido = Sonidos.Instancia.Activado;
            _preferencias.Jugar = _jugarVM.ExportarPreferencias();
            _preferencias.Test = _testVM.ExportarPreferencias();
            _preferencias.Resultados = _resultadosVM.ExportarPreferencias();
            _preferencias.Entrenar = _entrenarVM.ExportarPreferencias();
            _preferencias.Guardar();
        }

        /// <summary>Tras guardar nuevas rutas en Ajustes, las pantallas vuelven a buscar modelos y ejecuciones.</summary>
        private void AlCambiarRutas()
        {
            _testVM.RecargarModelos();
            _resultadosVM.RecargarEjecuciones();
            _entrenarVM.RecargarModelos();
        }

        private void CambiarFrase()
        {
            string nueva;
            do nueva = Frases[_azar.Next(Frases.Length)];
            while (nueva == Frase && Frases.Length > 1);
            Frase = nueva;
        }
    }
}
