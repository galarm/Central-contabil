using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace CentralContabil.App.Infra;

/// <summary>
/// Aplica a identidade visual em TODAS as janelas do aplicativo: fundo, texto e fonte (Poppins)
/// definidos em App.xaml, e a barra de título do Windows na mesma cor do app.
/// Também dá nome acessível aos campos a partir do rótulo que está logo acima deles.
/// </summary>
public static class TemaEscuro
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    public static void Registrar()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) => Aplicar((Window)s)));
        EventManager.RegisterClassHandler(typeof(Control), FrameworkElement.LoadedEvent, new RoutedEventHandler(NomearCampo));
    }

    public static void Aplicar(Window w)
    {
        var app = Application.Current;
        if (w.ReadLocalValue(Control.BackgroundProperty) == DependencyProperty.UnsetValue)
            w.Background = (Brush)app.FindResource("Fundo");
        w.Foreground = (Brush)app.FindResource("Texto");
        w.FontFamily = (FontFamily)app.FindResource("Fonte");
        w.FontSize = 14;
        // Pede algarismos de mesma largura. A Poppins NÃO tem esse recurso (tnum), então com ela
        // isto não tem efeito; fica para o caso de a fonte dos números mudar (ver DESIGN_SYSTEM.md).
        System.Windows.Documents.Typography.SetNumeralAlignment(w, FontNumeralAlignment.Tabular);
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            var sim = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ e Windows 11)
            if (DwmSetWindowAttribute(hwnd, 20, ref sim, sizeof(int)) != 0) DwmSetWindowAttribute(hwnd, 19, ref sim, sizeof(int));
            // Windows 11: barra de título na cor do Fundo com o Texto principal (35 = cor da barra, 36 = cor do texto).
            var fundo = CorWindows((Color)app.FindResource("CorFundo"));
            var texto = CorWindows((Color)app.FindResource("CorTexto"));
            DwmSetWindowAttribute(hwnd, 35, ref fundo, sizeof(int));
            DwmSetWindowAttribute(hwnd, 36, ref texto, sizeof(int));
        }
        catch (DllNotFoundException) { /* Windows antigo: barra de título fica como está */ }
    }

    /// <summary>COLORREF do Windows: 0x00BBGGRR.</summary>
    private static int CorWindows(Color c) => c.R | (c.G << 8) | (c.B << 16);

    /// <summary>
    /// Campo sem nome acessível recebe o texto do rótulo imediatamente acima dele
    /// (ex.: "Competência"), para leitores de tela e para a auditoria de acessibilidade.
    /// </summary>
    private static void NomearCampo(object sender, RoutedEventArgs e)
    {
        if (sender is not (TextBox or PasswordBox or ComboBox or DatePicker)) return;
        var campo = (FrameworkElement)sender;
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(campo))) return;
        if (campo.Parent is not Panel painel) return;
        var i = painel.Children.IndexOf(campo);
        for (var k = i - 1; k >= 0; k--)
        {
            if (painel.Children[k] is TextBlock t && !string.IsNullOrWhiteSpace(t.Text))
            {
                AutomationProperties.SetName(campo, t.Text.TrimEnd(' ', '*'));
                return;
            }
        }
    }
}
