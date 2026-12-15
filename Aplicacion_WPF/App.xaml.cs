using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Aplicacion_WPF.Services;

namespace Aplicacion_WPF
{
    /// <summary>
    /// Arranque de la aplicación. Además engancha el sonido de clic a todos los botones,
    /// casillas y desplegables de la app de una vez, sin tocar cada vista.
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Botones, casillas de verificación y el botón de los desplegables (todos son ButtonBase)
            EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent,
                new RoutedEventHandler((_, _) => Sonidos.Instancia.Reproducir(Sonido.Clic)));

            // Casillas de las listas (juegos, métodos...) y opciones de los desplegables
            EventManager.RegisterClassHandler(typeof(ListBoxItem), UIElement.PreviewMouseLeftButtonDownEvent,
                new MouseButtonEventHandler((_, _) => Sonidos.Instancia.Reproducir(Sonido.Clic)));

            // Pestañas de Test y Entrenar
            EventManager.RegisterClassHandler(typeof(TabItem), UIElement.PreviewMouseLeftButtonDownEvent,
                new MouseButtonEventHandler((_, _) => Sonidos.Instancia.Reproducir(Sonido.Clic)));
        }
    }
}
