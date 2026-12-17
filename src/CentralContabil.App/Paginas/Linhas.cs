using System.Windows.Media;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.App.Infra;

namespace CentralContabil.App.Paginas;

// Linhas já formatadas para as tabelas (DataGrid).

public sealed class LinhaObrigacao(ObrigacaoDto o)
{
    public ObrigacaoDto Dados => o;
    public Guid Id => o.Id;
    public Guid EmpresaId => o.EmpresaId;
    public string Vencimento => Rotulos.Data(o.Vencimento);
    public string Nome => o.Nome;
    public string Tipo => Rotulos.De(Rotulos.TiposObrigacao, o.Tipo);
    public string Empresa => o.EmpresaNome;
    public string Competencia => Rotulos.Competencia(o.Competencia);
    public string Responsavel => o.Responsavel ?? "— ninguém —";
    public string Situacao => Dominio.Vencimento.RotulosSituacao[o.Situacao] +
                              (o.Status == "concluida" ? $" · {o.ConcluidaPor} em {Ui.Momento(o.ConcluidaEm)}" : "");
    public bool Pendente => o.Status == "pendente";
    public Brush Fundo => o.Situacao switch
    {
        "atrasada" => new SolidColorBrush(Color.FromRgb(0x3A, 0x1E, 0x27)),
        "vence_em_breve" => new SolidColorBrush(Color.FromRgb(0x35, 0x2E, 0x1D)),
        _ => Brushes.Transparent,
    };
}

public sealed class LinhaDocumento(DocumentoResumo d)
{
    public Guid Id => d.Id;
    public string Nome => d.NomeOriginal + (d.DuplicadoDe is null ? "" : "  (duplicado)");
    public string Empresa => d.EmpresaNome ?? "— sem empresa —";
    public string Tipo => Rotulos.De(Rotulos.TiposDocumento, d.Tipo);
    public string Competencia => Rotulos.Competencia(d.Competencia);
    public string Canal => Rotulos.De(Rotulos.Canais, d.CanalOrigem);
    public string Recebido => $"{Ui.Momento(d.CriadoEm)} · {d.CriadoPorNome}";
    public string Status => StatusDocumento.Rotulos.GetValueOrDefault(d.Status, d.Status) +
                            (d.Verificacao == "limpo" ? "" : $" · {Rotulos.De(Rotulos.Verificacoes, d.Verificacao)}");
    public Brush Fundo => d.Verificacao is "infectado" or "rejeitado" || d.Status is "com_problema" or "pendente_resolucao"
        ? new SolidColorBrush(Color.FromRgb(0x3A, 0x1E, 0x27))
        : d.Status == "aguardando_identificacao" ? new SolidColorBrush(Color.FromRgb(0x35, 0x2E, 0x1D)) : Brushes.Transparent;
}

public sealed class LinhaEmpresa(EmpresaResumo e)
{
    public Guid Id => e.Id;
    public bool Marcada { get; set; }
    public string RazaoSocial => e.RazaoSocial + (e.NomeFantasia is null ? "" : $"  ({e.NomeFantasia})");
    public string Cnpj => Dominio.Cnpj.Formatar(e.Cnpj);
    public string Regime => e.RegimeAtual is null ? "Sem regime" : Rotulos.De(Rotulos.Regimes, e.RegimeAtual);
    public string Dominio_ => e.CodigoDominio ?? "—";
    public string Situacao => Rotulos.De(Rotulos.Situacoes, e.Situacao);
    public string Responsaveis => e.Responsaveis ?? "— ninguém —";
}
