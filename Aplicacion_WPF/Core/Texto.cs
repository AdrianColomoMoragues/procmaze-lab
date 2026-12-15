using System;

namespace Aplicacion_WPF.Core
{
    public static class Texto
    {
        /// <summary>La última línea no vacía de un traceback de Python suele ser el mensaje de error útil.</summary>
        public static string UltimaLinea(string texto)
        {
            var lineas = texto.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return lineas.Length > 0 ? lineas[^1] : "sin mensaje";
        }
    }
}
