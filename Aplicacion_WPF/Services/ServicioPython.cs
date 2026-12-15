using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    public class ServicioPython : IServicioPython
    {
        private readonly ConfiguracionBackend _config;

        /// <summary>Carpeta con los scripts del backend, copiada junto al ejecutable al compilar (ver .csproj).</summary>
        private static string CarpetaBackend => Path.Combine(AppContext.BaseDirectory, "Backend");

        public ServicioPython(ConfiguracionBackend config)
        {
            _config = config;
        }

        public bool PythonDisponible => File.Exists(_config.RutaPython);

        public string RutaPython => _config.RutaPython;

        private ProcessStartInfo CrearInfo(bool conEntrada, string? rutaPython = null, string? carpetaProyecto = null)
        {
            var info = new ProcessStartInfo
            {
                FileName = rutaPython ?? _config.RutaPython,
                UseShellExecute = false,
                CreateNoWindow = true,              // sin consola negra
                RedirectStandardInput = conEntrada,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                // Texto en UTF-8 en los dos sentidos (tildes, ñ, ±) aunque Windows use otra página de códigos
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            info.Environment["PYTHONIOENCODING"] = "utf-8";

            // Directorio de trabajo = proyecto de Python, para poder importar envs y agents
            var carpeta = carpetaProyecto ?? _config.CarpetaProyecto;
            if (Directory.Exists(carpeta))
                info.WorkingDirectory = carpeta;

            // -u: salida sin búfer, para recibir los datos según se generan
            info.ArgumentList.Add("-u");
            return info;
        }

        public async Task<ResultadoPython> EjecutarModuloAsync(string modulo, IEnumerable<string> argumentos)
        {
            var info = CrearInfo(conEntrada: false);
            info.ArgumentList.Add("-m");
            info.ArgumentList.Add(modulo);
            foreach (var argumento in argumentos)
                info.ArgumentList.Add(argumento);

            return await EjecutarAsync(info);
        }

        public async Task<ResultadoPython> EjecutarScriptAsync(string script, IEnumerable<string> argumentos)
        {
            var rutaScript = Path.Combine(CarpetaBackend, script);
            if (!File.Exists(rutaScript))
                throw new FileNotFoundException($"No se encuentra el script: {rutaScript}");

            var info = CrearInfo(conEntrada: false);
            info.ArgumentList.Add(rutaScript);
            foreach (var argumento in argumentos)
                info.ArgumentList.Add(argumento);

            return await EjecutarAsync(info);
        }

        public async Task<ResultadoPython> ComprobarEntornoAsync(string rutaPython, string carpetaProyecto)
        {
            var rutaScript = Path.Combine(CarpetaBackend, "comprobar_entorno.py");
            var info = CrearInfo(conEntrada: false, rutaPython, carpetaProyecto);
            info.ArgumentList.Add(rutaScript);
            info.ArgumentList.Add("--proyecto");
            info.ArgumentList.Add(carpetaProyecto);
            return await EjecutarAsync(info);
        }

        private static async Task<ResultadoPython> EjecutarAsync(ProcessStartInfo info)
        {
            using var proceso = new Process { StartInfo = info };
            proceso.Start();

            // Leer stdout y stderr a la vez evita que el proceso se bloquee si se llena uno de los dos
            var lecturaSalida = proceso.StandardOutput.ReadToEndAsync();
            var lecturaErrores = proceso.StandardError.ReadToEndAsync();

            await proceso.WaitForExitAsync();
            var salida = await lecturaSalida;
            var errores = await lecturaErrores;

            return new ResultadoPython(proceso.ExitCode, errores, salida);
        }

        /// <summary>Sesión con un script de Backend/ que habla el protocolo de protocolo.py.</summary>
        private ISesionJuego CrearSesion(string script, IEnumerable<string> argumentos)
        {
            var rutaScript = Path.Combine(CarpetaBackend, script);
            if (!File.Exists(rutaScript))
                throw new FileNotFoundException($"No se encuentra el script: {rutaScript}");

            var info = CrearInfo(conEntrada: true);
            info.ArgumentList.Add(rutaScript);
            foreach (var argumento in argumentos)
                info.ArgumentList.Add(argumento);

            return new SesionJuego(info);
        }

        public ISesionJuego CrearSesionJuego(string juego, string dificultad, int? semillaNivel)
        {
            var argumentos = new List<string> { "--env-name", juego, "--distribution-mode", dificultad };
            if (semillaNivel is int semilla)
            {
                argumentos.Add("--level-seed");
                argumentos.Add(semilla.ToString(CultureInfo.InvariantCulture));
            }
            return CrearSesion("procgen_juego.py", argumentos);
        }

        public ISesionJuego CrearSesionEntrenamiento(string rutaConfig) =>
            CrearSesion("entrenar.py", new[] { "--config", rutaConfig });

        public ISesionJuego CrearSesionTest(string rutaModelo, string niveles, int episodios, int fps, string politica,
                                            int? nivel = null, string? carpetaGrabacion = null)
        {
            var argumentos = new List<string>
            {
                "--modelo", rutaModelo,
                "--niveles", niveles,
                "--episodios", episodios.ToString(CultureInfo.InvariantCulture),
                "--fps", fps.ToString(CultureInfo.InvariantCulture),
                "--politica", politica,
            };
            if (nivel is int n)
            {
                argumentos.Add("--nivel");
                argumentos.Add(n.ToString(CultureInfo.InvariantCulture));
            }
            if (carpetaGrabacion is not null)
            {
                argumentos.Add("--grabar");
                argumentos.Add(carpetaGrabacion);
            }
            return CrearSesion("procgen_test.py", argumentos);
        }
    }
}
