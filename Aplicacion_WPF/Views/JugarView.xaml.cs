using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aplicacion_WPF.ViewModels;

namespace Aplicacion_WPF.Views
{
    /// <summary>
    /// Code-behind solo para lo que es de la vista: capturar el teclado y el foco.
    /// Traduce las teclas de WPF a los nombres que usa Procgen y se las pasa al ViewModel.
    /// </summary>
    public partial class JugarView : UserControl
    {
        // Teclas de Procgen (procgen/env.py, get_combos)
        private static readonly Dictionary<Key, string> TeclasProcgen = new()
        {
            [Key.Left] = "LEFT",
            [Key.Right] = "RIGHT",
            [Key.Up] = "UP",
            [Key.Down] = "DOWN",
            [Key.Q] = "Q",
            [Key.W] = "W",
            [Key.E] = "E",
            [Key.A] = "A",
            [Key.S] = "S",
            [Key.D] = "D",
        };

        private JugarViewModel? _vm;

        public JugarView()
        {
            InitializeComponent();

            PreviewKeyDown += AlPulsarTecla;
            PreviewKeyUp += AlSoltarTecla;
            IsKeyboardFocusWithinChanged += (_, e) =>
            {
                if (!(bool)e.NewValue) _vm?.SoltarTodas();
            };

            DataContextChanged += AlCambiarDataContext;
        }

        private void AlCambiarDataContext(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_vm is not null) _vm.PropertyChanged -= AlCambiarPropiedadVM;
            _vm = DataContext as JugarViewModel;
            if (_vm is not null) _vm.PropertyChanged += AlCambiarPropiedadVM;
        }

        // Al empezar la partida, el foco pasa al juego para que las flechas no muevan la lista
        private void AlCambiarPropiedadVM(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(JugarViewModel.Jugando) && _vm?.Jugando == true)
                AreaJuego.Focus();
        }

        private void AreaJuego_MouseDown(object sender, MouseButtonEventArgs e)
        {
            AreaJuego.Focus();
        }

        private void AlPulsarTecla(object sender, KeyEventArgs e)
        {
            if (_vm?.Jugando == true && TeclasProcgen.TryGetValue(e.Key, out var tecla))
            {
                if (!e.IsRepeat) _vm.PulsarTecla(tecla);
                e.Handled = true;   // que WPF no la use para mover el foco o la selección
            }
        }

        private void AlSoltarTecla(object sender, KeyEventArgs e)
        {
            if (_vm?.Jugando == true && TeclasProcgen.TryGetValue(e.Key, out var tecla))
            {
                _vm.SoltarTecla(tecla);
                e.Handled = true;
            }
        }
    }
}
