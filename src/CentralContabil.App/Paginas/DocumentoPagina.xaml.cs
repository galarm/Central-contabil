using System.IO;
using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using Microsoft.Win32;

namespace CentralContabil.App.Paginas;

public partial class DocumentoPagina : UserControl, IPagina
{
    private readonly Guid _id;
    private DocumentoDetalhe? _doc;

    public DocumentoPagina(Guid id)
    {
        InitializeComponent();
        _id = id;
        TriagemTipo.ItemsSource = Opcao.De(Rotulos.TiposDocumento);
        EditTipo.ItemsSource = Opcao.De(Rotulos.TiposDocumento);
    }

    public async Task CarregarAsync()
    {
        var d = _doc = await Sessao.Api.Get<DocumentoDetalhe>($"api/documentos/{_id}");
        var liberado = d.Verificacao == "limpo" && d.Local == "definitivo";
        Nome.Text = d.NomeOriginal;
        Resumo.Text = $"{StatusDocumento.Rotulos[d.Status]} · {Rotulos.De(Rotulos.Verificacoes, d.Verificacao)} · {d.EmpresaNome ?? "Sem empresa"}";
        BotaoEmpresa.Visibility = d.EmpresaId is null ? Visibility.Collapsed : Visibility.Visible;
        BotaoBaixar.IsEnabled = liberado;
        BotaoBaixar.Content = liberado ? "Baixar arquivo" : "Download bloqueado (quarentena)";

        AvisoSeguranca.Visibility = d.Verificacao == "limpo" ? Visibility.Collapsed : Visibility.Visible;
        AvisoSegurancaTexto.Text = $"Verificação de segurança: {d.VerificacaoDetalhe ?? "pendente"}";
        if (d.Iguais.Count > 0)
        {
            AvisoDuplicado.Visibility = Visibility.Visible;
            AvisoDuplicadoTexto.Text = "Arquivo idêntico (mesmo conteúdo) a: " + string.Join(", ", d.Iguais.Select(x => $"{x.NomeOriginal} ({Ui.Momento(x.CriadoEm)})"));
        }
        else if (d.DuplicadoDe is not null)
        {
            AvisoDuplicado.Visibility = Visibility.Visible;
            AvisoDuplicadoTexto.Text = "Já existia um arquivo idêntico no sistema (de uma empresa que você não acessa).";
        }
        else AvisoDuplicado.Visibility = Visibility.Collapsed;

        Info.Text =
            $"Tipo: {Rotulos.De(Rotulos.TiposDocumento, d.Tipo)}\nCompetência: {Rotulos.Competencia(d.Competencia)}\n" +
            $"Canal de origem: {Rotulos.De(Rotulos.Canais, d.CanalOrigem)}\nQuem enviou: {d.EnviadoPor ?? "—"}\n" +
            $"Registrado por: {d.CriadoPorNome} em {Ui.Momento(d.CriadoEm)}\nTamanho: {Ui.Tamanho(d.Tamanho)} {(d.Mime is null ? "" : $"({d.Mime})")}\n" +
            $"Armazenamento: {(d.Local == "definitivo" ? "Definitivo" : "Quarentena")}\nSHA-256: {d.Sha256}\nObservação: {d.Observacao ?? "—"}";
        BotaoReverificar.Visibility = Sessao.EhAdmin && d.Verificacao is "indisponivel" or "pendente" ? Visibility.Visible : Visibility.Collapsed;

        var triar = d.EmpresaId is null && d.Verificacao == "limpo";
        CartaoTriagem.Visibility = triar ? Visibility.Visible : Visibility.Collapsed;
        CartaoStatus.Visibility = triar ? Visibility.Collapsed : Visibility.Visible;
        if (triar && TriagemEmpresa.ItemsSource is null)
        {
            TriagemEmpresa.ItemsSource = Ui.OpcoesEmpresas(await Sessao.Api.Get<List<OpcaoEmpresa>>("api/empresas/opcoes"));
            TriagemTipo.SelectedValue = d.Tipo;
            TriagemCompetencia.Text = d.Competencia ?? "";
        }

        NovoStatus.ItemsSource = d.ProximosStatus.Select(s => new Opcao(s, StatusDocumento.Rotulos[s])).ToList();
        NovoStatus.SelectedIndex = d.ProximosStatus.Count > 0 ? 0 : -1;
        FormStatus.Visibility = d.ProximosStatus.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SemMudanca.Visibility = d.ProximosStatus.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        SemMudanca.Text = d.Verificacao != "limpo" ? "Arquivo não liberado: o status não pode ser alterado." : "Nenhuma mudança disponível.";

        EditTipo.SelectedValue = d.Tipo;
        EditCompetencia.Text = d.Competencia ?? "";
        EditObservacao.Text = d.Observacao ?? "";
        LinhaTempo.ItemsSource = Ui.Atividades(await Sessao.Api.Get<List<AtividadeDto>>($"api/documentos/{_id}/linha-do-tempo"));
    }

    private async Task Recarregar() => await Ui.Rodar(CarregarAsync);

    private void Empresa_Click(object sender, RoutedEventArgs e)
    {
        if (_doc?.EmpresaId is { } id) PrincipalJanela.Atual.Ir(new EmpresaPagina(id));
    }

    private async void Baixar_Click(object sender, RoutedEventArgs e)
    {
        if (_doc is null) return;
        var d = new SaveFileDialog { FileName = _doc.NomeOriginal, Title = "Salvar documento" };
        if (d.ShowDialog() != true) return;
        await Ui.Rodar(async () =>
        {
            var bytes = await Sessao.Api.Baixar($"api/documentos/{_id}/arquivo");
            await File.WriteAllBytesAsync(d.FileName, bytes);
        }, "Arquivo salvo.");
        await Recarregar();
    }

    private async void Reverificar_Click(object sender, RoutedEventArgs e)
    {
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/documentos/{_id}/verificar-novamente"))) await Recarregar();
    }

    private async void Triar_Click(object sender, RoutedEventArgs e)
    {
        if (TriagemEmpresa.SelectedValue is not Guid empresa) { MessageBox.Show("Escolha a empresa.", "Central Contábil"); return; }
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/documentos/{_id}/triagem",
                new PedidoTriagem(empresa, Ui.Texto(TriagemTipo), TriagemCompetencia.Text.Trim())), "Documento vinculado à empresa."))
            await Recarregar();
    }

    private async void Status_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Texto(NovoStatus) == "") return;
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/documentos/{_id}/status", new PedidoStatus(Ui.Texto(NovoStatus), Comentario.Text.Trim()))))
        {
            Comentario.Clear();
            await Recarregar();
        }
    }

    private async void SalvarDados_Click(object sender, RoutedEventArgs e)
    {
        if (await Ui.Rodar(() => Sessao.Api.Put($"api/documentos/{_id}",
                new PedidoDadosDocumento(Ui.Texto(EditTipo), EditCompetencia.Text.Trim(), EditObservacao.Text.Trim())), "Dados atualizados."))
            await Recarregar();
    }
}
