using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Infra;

/// <summary>Item de caixa de seleção: código guardado + texto mostrado.</summary>
public sealed record Opcao(string Codigo, string Texto)
{
    public override string ToString() => Texto;

    public static List<Opcao> De(IReadOnlyDictionary<string, string> mapa, string? primeiro = null)
    {
        var l = mapa.Select(kv => new Opcao(kv.Key, kv.Value)).ToList();
        if (primeiro is not null) l.Insert(0, new Opcao("", primeiro));
        return l;
    }
}

/// <summary>Uma linha da linha do tempo.</summary>
public sealed class LinhaAtividade(AtividadeDto a)
{
    public string Quando => $"{Ui.Momento(a.CriadoEm)} · {a.UsuarioNome ?? "Sistema"}";
    public string Descricao => a.Descricao;
    public string Valores => $"Antes: {a.Antes ?? "—"}\nDepois: {a.Depois ?? "—"}";
    public Visibility TemValores => a.Antes is null && a.Depois is null ? Visibility.Collapsed : Visibility.Visible;
}

public static class Ui
{
    public static string Momento(DateTime? utc) =>
        utc is null ? "—" : DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    public static List<LinhaAtividade> Atividades(IEnumerable<AtividadeDto> l) => l.Select(a => new LinhaAtividade(a)).ToList();

    /// <summary>Roda uma ação no servidor mostrando a ampulheta; erros viram uma mensagem amigável.</summary>
    public static async Task<bool> Rodar(Func<Task> acao, string? sucesso = null)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            await acao();
            Mouse.OverrideCursor = null;
            if (sucesso is not null) MessageBox.Show(sucesso, "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
        catch (ErroApi e)
        {
            Mouse.OverrideCursor = null;
            if (e.Codigo != System.Net.HttpStatusCode.Unauthorized)
                MessageBox.Show(e.Message, "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        finally { Mouse.OverrideCursor = null; }
    }

    public static bool Confirmar(string pergunta) =>
        MessageBox.Show(pergunta, "Central Contábil", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static string Texto(ComboBox c) => c.SelectedValue as string ?? "";
    public static Guid? IdSelecionado(ComboBox c) => c.SelectedValue is Guid g ? g : null;

    public static string? Data(DatePicker d) => d.SelectedDate?.ToString("yyyy-MM-dd");

    public static string Tamanho(long bytes) => bytes < 1024 * 1024 ? $"{Math.Ceiling(bytes / 1024.0)} KB" : $"{bytes / 1024.0 / 1024.0:0.0} MB";

    /// <summary>Lista de empresas para caixas de seleção.</summary>
    public static List<KeyValuePair<Guid, string>> OpcoesEmpresas(IEnumerable<OpcaoEmpresa> l) =>
        l.Select(e => new KeyValuePair<Guid, string>(e.Id, $"{e.RazaoSocial} · {Cnpj.Formatar(e.Cnpj)}")).ToList();
}

public sealed class BoolParaVisibilidadeInvertida : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
