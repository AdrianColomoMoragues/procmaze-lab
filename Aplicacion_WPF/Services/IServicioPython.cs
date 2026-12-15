using System.Collections.Generic;
using System.Threading.Tasks;

namespace Aplicacion_WPF.Services
{
    /// <summary>Resultado de ejecutar un proceso de Python (Salida = lo que escribió por stdout).</summary>
    public record ResultadoPython(int CodigoSalida, string Errores, string Salida = "")
    {
        public bool Correcto => CodigoSalida == 0;
    }

    /// <summary>
    /// Lanza procesos de Python con el entorno configurado en config.json.
    /// </summary>
    public interface IServicioPython
    {
        /// <summary>Indica si el python.exe configurado existe.</summary>
        bool PythonDisponible { get; }

        /// <summary>Ruta configurada de python.exe (para mostrarla en los mensajes de error).</summary>
        string RutaPython { get; }

        /// <summary>
        /// Ejecuta "python -m modulo argumentos" sin bloquear la interfaz y espera a que termine.
        /// </summary>
        Task<ResultadoPython> EjecutarModuloAsync(string modulo, IEnumerable<string> argumentos);

        /// <summary>
        /// Ejecuta un script de Backend/ ("python script.py argumentos") y espera a que termine.
        /// </summary>
        Task<ResultadoPython> EjecutarScriptAsync(string script, IEnumerable<string> argumentos);

        /// <summary>
        /// Prepara una partida de un juego de Procgen que se dibuja dentro de WPF (Backend/procgen_juego.py).
        /// Hay que suscribirse a sus eventos y luego llamar a Iniciar().
        /// </summary>
        ISesionJuego CrearSesionJuego(string juego, string dificultad, int? semillaNivel);

        /// <summary>
        /// Ejecuta Backend/comprobar_entorno.py con el python.exe y la carpeta indicados (los del formulario de Ajustes,
        /// aunque todavía no se hayan guardado). La salida es una lista JSON de comprobaciones.
        /// </summary>
        Task<ResultadoPython> ComprobarEntornoAsync(string rutaPython, string carpetaProyecto);

        /// <summary>
        /// Prepara un entrenamiento (Backend/entrenar.py) con el config.json que genera la pantalla Entrenar.
        /// Manda eventos inicio, fase, progreso, evaluacion, registro y fin; Detener() lo para guardando el modelo.
        /// </summary>
        ISesionJuego CrearSesionEntrenamiento(string rutaConfig);

        /// <summary>
        /// Prepara un test de un agente entrenado que se dibuja dentro de WPF (Backend/procgen_test.py).
        /// niveles: "train" o "test". politica: "voraz", "epsilon", "sortear" o "probable".
        /// nivel: si no es null, todos los episodios se juegan en ese nivel (semilla de Procgen).
        /// carpetaGrabacion: si no es null, se guardan ahí los GIF del test (Backend/grabador_gif.py).
        /// </summary>
        ISesionJuego CrearSesionTest(string rutaModelo, string niveles, int episodios, int fps, string politica,
                                     int? nivel = null, string? carpetaGrabacion = null);
    }
}
