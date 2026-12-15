using System.Collections.Generic;
using Aplicacion_WPF.Core;
using Aplicacion_WPF.Models;

namespace Aplicacion_WPF.ViewModels
{
    /// <summary>Un hiperparámetro editable en la pantalla Entrenar.</summary>
    public class ParametroViewModel : ViewModelBase
    {
        private readonly DefinicionParametro _definicion;

        public ParametroViewModel(DefinicionParametro definicion)
        {
            _definicion = definicion;
            _valor = definicion.ValorInicial;
        }

        public string Clave => _definicion.Clave;
        public string Nombre => _definicion.Nombre;
        public string Descripcion => _definicion.Descripcion;
        public IReadOnlyList<string>? Opciones => _definicion.Opciones;

        /// <summary>Texto pequeño bajo el nombre: clave del YAML y valor de los configs.</summary>
        public string Detalle => $"{Clave} · valor del config: {_definicion.ValorInicial}";

        // Para mostrar el control adecuado en la vista
        public bool EsNumero => _definicion.Tipo == TipoParametro.Numero;
        public bool EsBooleano => _definicion.Tipo == TipoParametro.Booleano;
        public bool EsOpciones => _definicion.Tipo == TipoParametro.Opciones;

        private string _valor;
        /// <summary>Valor como texto, tal como iría al YAML.</summary>
        public string Valor
        {
            get => _valor;
            set
            {
                if (SetProperty(ref _valor, value))
                    OnPropertyChanged(nameof(ValorBool));
            }
        }

        /// <summary>Para la casilla de los parámetros sí/no.</summary>
        public bool ValorBool
        {
            get => _valor == "true";
            set => Valor = value ? "true" : "false";
        }
    }
}
