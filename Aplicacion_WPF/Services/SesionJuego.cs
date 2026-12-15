using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.Services
{
    /// <summary>
    /// Habla con Backend/procgen_juego.py:
    ///  - stdin: líneas de texto "teclas LEFT UP" y "salir".
    ///  - stdout: mensajes binarios = tipo (1 byte) + longitud (int32) + datos.
    ///      'F' imagen: ancho (uint16) + alto (uint16) + píxeles RGB.
    ///      'O' imagen de 64x64 que recibe la red (mismo formato que 'F').
    ///      'E' evento: JSON.
    ///  - stderr: errores (se guardan para mostrar el último si el proceso falla).
    /// </summary>
    public sealed class SesionJuego : ISesionJuego
    {
        private static readonly JsonSerializerOptions OpcionesJson = new() { PropertyNameCaseInsensitive = true };

        private readonly Process _proceso;
        private readonly StringBuilder _errores = new();
        private readonly object _lockEscritura = new();
        private int _detenida;

        public event Action<ImagenJuego>? ImagenRecibida;
        public event Action<ImagenJuego>? ObservacionRecibida;
        public event Action<EventoJuego>? EventoRecibido;
        public event Action<ResultadoPython>? Terminada;

        public SesionJuego(ProcessStartInfo info)
        {
            _proceso = new Process { StartInfo = info };
        }

        public void Iniciar()
        {
            _proceso.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null) return;
                lock (_errores) _errores.AppendLine(e.Data);
            };

            _proceso.Start();
            _proceso.BeginErrorReadLine();

            // La lectura de imágenes va en otro hilo para no congelar la interfaz
            Task.Run(BucleLectura);
        }

        private void BucleLectura()
        {
            try
            {
                var flujo = _proceso.StandardOutput.BaseStream;
                var cabecera = new byte[5];

                while (LeerExacto(flujo, cabecera))
                {
                    char tipo = (char)cabecera[0];
                    int longitud = BitConverter.ToInt32(cabecera, 1);   // little-endian, como en Python "<I"

                    var datos = new byte[longitud];
                    if (!LeerExacto(flujo, datos))
                        break;

                    if (tipo == 'F' || tipo == 'O')
                    {
                        int ancho = BitConverter.ToUInt16(datos, 0);
                        int alto = BitConverter.ToUInt16(datos, 2);
                        var pixeles = new byte[longitud - 4];
                        Buffer.BlockCopy(datos, 4, pixeles, 0, pixeles.Length);
                        var imagen = new ImagenJuego(pixeles, ancho, alto);
                        if (tipo == 'F')
                            ImagenRecibida?.Invoke(imagen);
                        else
                            ObservacionRecibida?.Invoke(imagen);
                    }
                    else if (tipo == 'E')
                    {
                        // Un evento que no se entiende se salta: si se dejara de leer, Python se bloquearía al escribir
                        EventoJuego? evento = null;
                        try
                        {
                            evento = JsonSerializer.Deserialize<EventoJuego>(datos, OpcionesJson);
                        }
                        catch (JsonException)
                        {
                        }
                        if (evento is not null)
                            EventoRecibido?.Invoke(evento);
                    }
                }
            }
            catch (Exception)
            {
                // La tubería se ha cerrado (el proceso ha terminado o se ha matado)
            }

            _proceso.WaitForExit();
            string errores;
            lock (_errores) errores = _errores.ToString();

            Terminada?.Invoke(new ResultadoPython(_proceso.ExitCode, errores));
            _proceso.Dispose();
        }

        /// <summary>Lee exactamente buffer.Length bytes; false si el flujo se acaba antes.</summary>
        private static bool LeerExacto(Stream flujo, byte[] buffer)
        {
            int leidos = 0;
            while (leidos < buffer.Length)
            {
                int n = flujo.Read(buffer, leidos, buffer.Length - leidos);
                if (n == 0) return false;
                leidos += n;
            }
            return true;
        }

        public void EnviarOpcion(string clave, string valor)
        {
            EscribirLinea($"opcion {clave} {valor}");
        }

        public void EnviarTeclas(IEnumerable<string> teclas)
        {
            EscribirLinea("teclas " + string.Join(' ', teclas));
        }

        public int EsperaAlCerrarMs { get; set; } = 2000;

        public void Detener()
        {
            if (Interlocked.Exchange(ref _detenida, 1) == 1)
                return;

            EscribirLinea("salir");

            Task.Run(() =>
            {
                try
                {
                    if (!_proceso.WaitForExit(EsperaAlCerrarMs))
                        _proceso.Kill(entireProcessTree: true);
                }
                catch (Exception)
                {
                    // Ya había terminado
                }
            });
        }

        private void EscribirLinea(string linea)
        {
            lock (_lockEscritura)
            {
                try
                {
                    _proceso.StandardInput.WriteLine(linea);
                    _proceso.StandardInput.Flush();
                }
                catch (Exception)
                {
                    // El proceso ya no está escuchando
                }
            }
        }
    }
}
