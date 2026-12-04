using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FanVerse.Views;

/// Mantiene el contenido de la ventana 
/// maximizada dentro del área de trabajo.
public sealed class MarcoVentana : Border
{
    private Window? _ventana;
    private bool _ajustePendiente;

    public MarcoVentana()
    {
        Loaded += MarcoCargado;
        Unloaded += MarcoDescargado;
        SizeChanged += (_, _) => SolicitarAjuste();
    }

    private void MarcoCargado(object sender, RoutedEventArgs e)
    {
        _ventana = Window.GetWindow(this);

        if (_ventana is null)
        {
            return;
        }

        _ventana.StateChanged += VentanaCambiada;
        _ventana.LocationChanged += VentanaCambiada;
        _ventana.DpiChanged += VentanaDpiCambiado;

        AplicarEsquinasDeWindows();
        SolicitarAjuste();
    }

    private void MarcoDescargado(object sender, RoutedEventArgs e)
    {
        if (_ventana is null)
        {
            return;
        }

        _ventana.StateChanged -= VentanaCambiada;
        _ventana.LocationChanged -= VentanaCambiada;
        _ventana.DpiChanged -= VentanaDpiCambiado;
        _ventana = null;
    }

    private void VentanaCambiada(object? sender, EventArgs e) => SolicitarAjuste();

    private void VentanaDpiCambiado(object sender, DpiChangedEventArgs e) => SolicitarAjuste();

    private void SolicitarAjuste()
    {
        if (_ajustePendiente)
        {
            return;
        }

        _ajustePendiente = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(AjustarAlMonitor));
    }

    private void AjustarAlMonitor()
    {
        _ajustePendiente = false;

        if (_ventana?.WindowState != WindowState.Maximized)
        {
            Padding = new Thickness(0);
            return;
        }

        if (PresentationSource.FromVisual(this) is not HwndSource origen ||
            ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        const uint monitorMasCercano = 2;
        nint monitor = MonitorFromWindow(origen.Handle, monitorMasCercano);
        var informacion = new InformacionMonitor { Tamano = Marshal.SizeOf<InformacionMonitor>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref informacion))
        {
            return;
        }

        // PointToScreen y el área de trabajo de Windows están en píxeles físicos.
        var marco = new Rect(PointToScreen(new Point(0, 0)),
                             PointToScreen(new Point(ActualWidth, ActualHeight)));
        RectanguloNativo zona = informacion.AreaTrabajo;
        var trabajo = new Rect(new Point(zona.Izquierda, zona.Arriba),
                               new Point(zona.Derecha, zona.Abajo));
        Padding = CalcularEspacioInterior(marco, trabajo, VisualTreeHelper.GetDpi(this));
    }

    private void AplicarEsquinasDeWindows()
    {
        if (_ventana is null ||
            !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            return;
        }

        nint identificador = new WindowInteropHelper(_ventana).Handle;

        if (identificador == 0)
        {
            return;
        }

        const int atributoEsquinas = 33;

        int preferencia = 2;

        int resultado = DwmSetWindowAttribute(
            identificador,
            atributoEsquinas,
            ref preferencia,
            sizeof(int));

        if (resultado < 0)
        {
            System.Diagnostics.Debug.WriteLine(
                $"No se pudo aplicar el redondeo: 0x{resultado:X8}");
        }
    }

    internal static Thickness CalcularEspacioInterior(Rect marco, Rect trabajo, DpiScale dpi) =>
        new(Math.Max(0, trabajo.Left - marco.Left) / dpi.DpiScaleX,
            Math.Max(0, trabajo.Top - marco.Top) / dpi.DpiScaleY,
            Math.Max(0, marco.Right - trabajo.Right) / dpi.DpiScaleX,
            Math.Max(0, marco.Bottom - trabajo.Bottom) / dpi.DpiScaleY);


    /// WINDOWS
    
    /// La siguiente parte permite que nuestro código se comunique con la API de Windows 
    /// para obtener información sobre el monitor y aplicar ciertas configuraciones a la ventana. 
    /// Esto incluye estructuras para representar rectángulos y la información del monitor, así 
    /// como funciones importadas de las bibliotecas de Windows.


    [StructLayout(LayoutKind.Sequential)]
    private struct RectanguloNativo
    {
        public int Izquierda;
        public int Arriba;
        public int Derecha;
        public int Abajo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InformacionMonitor
    {
        public int Tamano;
        public RectanguloNativo AreaMonitor;
        public RectanguloNativo AreaTrabajo;
        public uint Indicadores;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint ventana, uint indicadores);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref InformacionMonitor informacion);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        nint ventana,
        int atributo,
        ref int valor,
        int tamano);
}
