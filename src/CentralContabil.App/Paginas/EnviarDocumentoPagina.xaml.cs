using System.IO;
using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using Microsoft.Win32;

namespace CentralContabil.App.Paginas;

public partial class EnviarDocumentoPagina : UserControl, IPagina
{
    private readonly Guid? _empresaInicial;
    private string? _caminho;
    private Guid? _ultimoEnviado;
    private bool _iniciado;

    public EnviarDocumentoPagina(Guid? empresa)
    {
        InitializeComponent();
        _empresaInicial = empresa;
        Aceitos.Text = $"Arquivo * ({string.Join(", ", TipoArquivo.ExtensoesAceitas)})";
        Tipo.ItemsSource = Opcao.De(Rotulos.TiposDocumento);
        Tipo.SelectedValue = "outro";
        Canal.ItemsSource = Opcao.De(Rotulos.Canais);
        Canal.SelectedValue = "whatsapp";
    }

    public async Task CarregarAsync()
    {
        if (_iniciado) return;
        var l = new List<KeyValuePair<Guid, string>> { new(Guid.Empty, "— Não identificada (vai para a triagem) —") };
        l.AddRange(Ui.OpcoesEmpresas(await Sessao.Api.Get<List<OpcaoEmpresa>>("api/empresas/opcoes")));
        Empresa.ItemsSource = l;
        Empresa.SelectedValue = _empresaInicial ?? Guid.Empty;
        _iniciado = true;
    }

    private void Escolher_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog
        {
            Title = "Escolha o documento",
            Filter = "Documentos aceitos|" + string.Join(";", TipoArquivo.ExtensoesAceitas.Select(x => "*." + x)),
        };
        if (d.ShowDialog() != true) return;
        _caminho = d.FileName;
        ArquivoEscolhido.Text = $"  {Path.GetFileName(_caminho)} ({Ui.Tamanho(new FileInfo(_caminho).Length)})";
    }

    private async void Enviar_Click(object sender, RoutedEventArgs e)
    {
        if (_caminho is null) { MessageBox.Show("Escolha um arquivo.", "Central Contábil"); return; }
        var empresa = Empresa.SelectedValue is Guid g && g != Guid.Empty ? g.ToString() : null;
        var campos = new Dictionary<string, string?>
        {
            ["empresaId"] = empresa, ["tipo"] = Ui.Texto(Tipo), ["competencia"] = Competencia.Text.Trim(),
            ["canalOrigem"] = Ui.Texto(Canal), ["enviadoPor"] = EnviadoPor.Text.Trim(), ["observacao"] = Observacao.Text.Trim(),
        };
        BotaoEnviar.IsEnabled = false;
        ResultadoEnvio? r = null;
        var nome = Path.GetFileName(_caminho);
        await Ui.Rodar(async () => r = await Sessao.Api.EnviarArquivo(_caminho, campos));
        BotaoEnviar.IsEnabled = true;
        if (r is null) return;

        _ultimoEnviado = r.DocumentoId;
        var liberado = r.Verificacao == "limpo";
        Resultado.Visibility = Visibility.Visible;
        Resultado.Background = (System.Windows.Media.Brush)FindResource(liberado ? "OkFundo" : "PerigoFundo");
        ResultadoTexto.Foreground = (System.Windows.Media.Brush)FindResource(liberado ? "Ok" : "Perigo");
        ResultadoTexto.Text = (liberado
            ? $"“{nome}” recebido e liberado pela verificação."
            : $"“{nome}” NÃO foi liberado ({Rotulos.De(Rotulos.Verificacoes, r.Verificacao)}): {r.Mensagem} O arquivo ficou em quarentena.")
            + (r.DuplicadoDescricao is null ? "" : $"\n⚠ {r.DuplicadoDescricao}");

        // Limpa o arquivo e os campos do cliente; mantém empresa, tipo e canal para o próximo envio.
        _caminho = null;
        ArquivoEscolhido.Text = "Nenhum arquivo escolhido";
        EnviadoPor.Clear();
        Observacao.Clear();
    }

    private void AbrirEnviado_Click(object sender, RoutedEventArgs e)
    {
        if (_ultimoEnviado is { } id) PrincipalJanela.Atual.Ir(new DocumentoPagina(id));
    }
}
