using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace CentralContabil.App.Infra;

/// <summary>
/// Aplica o tema escuro em TODAS as janelas do aplicativo: fundo, cor do texto, fonte
/// e a barra de título do Windows (que por padrão é branca).
/// </summary>
public static class TemaEscuro
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    public static void Registrar()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) => Aplicar((Window)s)));
    }

    public static void Aplicar(Window w)
    {
        var app = Application.Current;
        if (w.ReadLocalValue(Control.BackgroundProperty) == DependencyProperty.UnsetValue)
            w.Background = (Brush)app.FindResource("Fundo");
        w.Foreground = (Brush)app.FindResource("Texto");
        w.FontFamily = new FontFamily("Segoe UI");
        w.FontSize = 14;
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            var sim = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ e Windows 11)
            if (DwmSetWindowAttribute(hwnd, 20, ref sim, sizeof(int)) != 0) DwmSetWindowAttribute(hwnd, 19, ref sim, sizeof(int));
        }
        catch (DllNotFoundException) { /* Windows antigo: barra de título fica como está */ }
    }
}
