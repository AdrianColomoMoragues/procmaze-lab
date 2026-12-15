using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Aplicacion_WPF.Models;
using Aplicacion_WPF.Services;
using Aplicacion_WPF.ViewModels;

namespace Aplicacion_WPF
{
    /// <summary>
    /// Ventana principal. Toda la lógica está en MainViewModel; aquí solo se crean
    /// los servicios, se asigna el DataContext y se gestiona la pantalla completa (F11),
    /// que es algo exclusivo de la ventana.
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool _pantallaCompleta;
        private WindowState _estadoAnterior;

        public MainWindow()
        {
            InitializeComponent();
            PonerIcono();

            var config = ConfiguracionBackend.Cargar();
            DataContext = new MainViewModel(
                config,
                new ServicioDialogos(),
                new ServicioPython(config),
                new ServicioModelos(config),
                new ServicioResultados(config));

            // Preview: llega antes que a las vistas (Jugar usa las flechas, pero no F11 ni Esc)
            PreviewKeyDown += AlPulsarTecla;

            // Al cerrar (con Salir, la X o Alt+F4) se recuerdan las opciones y se detiene un entrenamiento en marcha
            Closing += (_, _) => (DataContext as MainViewModel)?.AlCerrar();
        }

        /// <summary>
        /// Icono de la ventana (Imagenes/icono.ico). Se carga aquí y no en el XAML para que,
        /// si el archivo no se puede leer, la app arranque igual con el icono por defecto.
        /// </summary>
        private void PonerIcono()
        {
            try
            {
                Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Imagenes/icono.ico"));
            }
            catch (Exception)
            {
                // Sin icono propio: Windows usa el del .exe o el genérico
            }
        }

        private void AlPulsarTecla(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F11)
            {
                CambiarPantallaCompleta(!_pantallaCompleta);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && _pantallaCompleta)
            {
                CambiarPantallaCompleta(false);
                e.Handled = true;
            }
        }

        /// <summary>Sin bordes y maximizada (como un juego) o de vuelta a ventana normal.</summary>
        private void CambiarPantallaCompleta(bool activar)
        {
            _pantallaCompleta = activar;
            if (activar)
            {
                _estadoAnterior = WindowState;
                // Hay que pasar por Normal para que Windows recalcule el tamaño sin bordes y tape la barra de tareas
                WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
            }
            else
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                ResizeMode = ResizeMode.CanResize;
                WindowState = _estadoAnterior;
            }
        }
    }
}
