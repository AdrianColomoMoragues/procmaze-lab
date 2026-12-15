using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>
    /// Pantalla "Jugar": el usuario elige uno de los 16 juegos y lo juega dentro de la ventana.
    /// Python ejecuta el juego (Backend/procgen_juego.py); aquí se reciben las imágenes
    /// y se le envían las teclas pulsadas.
    /// </summary>
    public class JugarViewModel : ViewModelBase
    {
        private readonly IServicioPython _python;

        private ISesionJuego? _sesion;
        private bool _detenidaPorUsuario;
        private readonly HashSet<string> _teclasPulsadas = new();

        public IReadOnlyList<JuegoProcgen> Juegos { get; } = CatalogoJuegos.Todos;

        public IReadOnlyList<string> Dificultades { get; } = new[] { "easy", "hard" };

        /// <summary>Imagen del juego (enlazada a Visor.Imagen en la vista).</summary>
        public ReceptorImagenes Visor { get; } = new();

        /// <summary>Marcador encima del juego.</summary>
        public MarcadorViewModel Marcador { get; } = new();

        private JuegoProcgen? _juegoSeleccionado;
        public JuegoProcgen? JuegoSeleccionado
        {
            get => _juegoSeleccionado;
            set => SetProperty(ref _juegoSeleccionado, value);
        }

        private string _dificultad = "easy";
        public string Dificultad
        {
            get => _dificultad;
            set => SetProperty(ref _dificultad, value);
        }

        private bool _usarNivelFijo;
        /// <summary>true: se juega siempre el mismo nivel (--level-seed). false: niveles aleatorios.</summary>
        public bool UsarNivelFijo
        {
            get => _usarNivelFijo;
            set => SetProperty(ref _usarNivelFijo, value);
        }

        private int _semillaNivel;
        public int SemillaNivel
        {
            get => _semillaNivel;
            set => SetProperty(ref _semillaNivel, value);
        }

        private bool _jugando;
        /// <summary>true mientras hay una partida en marcha.</summary>
        public bool Jugando
        {
            get => _jugando;
            private set
            {
                if (SetProperty(ref _jugando, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        private string _estado = "Elige un juego y pulsa Jugar.";
        public string Estado
        {
            get => _estado;
            set => SetProperty(ref _estado, value);
        }

        public ICommand JugarCommand { get; }
        public ICommand DetenerCommand { get; }

        public JugarViewModel(IServicioPython python)
        {
            _python = python;

            // Maze seleccionado por defecto, que es el juego del proyecto
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == "maze");

            JugarCommand = new RelayCommand(_ => Jugar(), _ => JuegoSeleccionado is not null && !Jugando);
            DetenerCommand = new RelayCommand(_ => Detener(), _ => Jugando);
        }

        // ---------- Partida ----------

        private void Jugar()
        {
            if (!_python.PythonDisponible)
            {
                Estado = $"No se encuentra Python en {_python.RutaPython}. Revisa config.json.";
                return;
            }

            var juego = JuegoSeleccionado!;
            _detenidaPorUsuario = false;
            _teclasPulsadas.Clear();

            try
            {
                var sesion = _python.CrearSesionJuego(juego.Id, Dificultad, UsarNivelFijo ? SemillaNivel : null);
                sesion.ImagenRecibida += Visor.Recibir;
                sesion.EventoRecibido += evento => HiloInterfaz.Ejecutar(() => AlRecibirEvento(evento));
                sesion.Terminada += resultado => HiloInterfaz.Ejecutar(() => AlTerminar(resultado));
                sesion.Iniciar();
                _sesion = sesion;
            }
            catch (Exception ex)
            {
                Estado = $"No se pudo lanzar el juego: {ex.Message}";
                return;
            }

            Jugando = true;
            Marcador.Reiniciar();
            Estado = $"Cargando {juego.Nombre}...";
        }

        /// <summary>Termina la partida en curso (también lo usa MainViewModel al cambiar de pantalla).</summary>
        public void Detener()
        {
            if (_sesion is null) return;
            _detenidaPorUsuario = true;
            _sesion.Detener();
        }

        private void AlRecibirEvento(EventoJuego evento)
        {
            switch (evento.Tipo)
            {
                case "listo":
                    Estado = $"Jugando a {JuegoSeleccionado?.Nombre}.";
                    break;
                case "paso":
                    Marcador.Paso(evento.Episodio, evento.Pasos, evento.Recompensa);
                    break;
                case "episodio":
                    Marcador.FinEpisodio(evento.Exito, evento.Recompensa, evento.Pasos);
                    Estado = $"Episodio {evento.N} terminado: recompensa {evento.Recompensa:0.##} en {evento.Pasos} pasos.";
                    break;
            }
        }

        private void AlTerminar(ResultadoPython resultado)
        {
            _sesion = null;
            _teclasPulsadas.Clear();
            Jugando = false;

            Estado = _detenidaPorUsuario || resultado.Correcto
                ? "Partida terminada."
                : $"El juego se ha cerrado con un error: {Texto.UltimaLinea(resultado.Errores)}";
        }

        // ---------- Teclado (lo llama la vista) ----------

        public void PulsarTecla(string tecla)
        {
            if (_sesion is not null && _teclasPulsadas.Add(tecla))
                _sesion.EnviarTeclas(_teclasPulsadas);
        }

        public void SoltarTecla(string tecla)
        {
            if (_sesion is not null && _teclasPulsadas.Remove(tecla))
                _sesion.EnviarTeclas(_teclasPulsadas);
        }

        /// <summary>Al perder el foco se sueltan todas, para que el personaje no se quede andando solo.</summary>
        public void SoltarTodas()
        {
            if (_sesion is not null && _teclasPulsadas.Count > 0)
            {
                _teclasPulsadas.Clear();
                _sesion.EnviarTeclas(_teclasPulsadas);
            }
        }

        // ---------- Preferencias (se recuerdan entre sesiones) ----------

        public void AplicarPreferencias(PreferenciasJugar p)
        {
            JuegoSeleccionado = Juegos.FirstOrDefault(j => j.Id == p.Juego) ?? JuegoSeleccionado;
            if (p.Dificultad is not null && Dificultades.Contains(p.Dificultad)) Dificultad = p.Dificultad;
            if (p.NivelFijo is bool fijo) UsarNivelFijo = fijo;
            if (p.Semilla is int semilla) SemillaNivel = semilla;
        }

        public PreferenciasJugar ExportarPreferencias() => new()
        {
            Juego = JuegoSeleccionado?.Id,
            Dificultad = Dificultad,
            NivelFijo = UsarNivelFijo,
            Semilla = SemillaNivel,
        };
    }
}
