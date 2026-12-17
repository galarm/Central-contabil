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
    /// <summary>Atrasada ou vencendo em até 7 dias: a linha aparece em negrito.</summary>
    public bool Atencao => o.Status == "pendente" && o.Situacao is "atrasada" or "vence_em_breve";
    public bool Atrasada => o.Status == "pendente" && o.Situacao == "atrasada";
    /// <summary>Cor do texto da situação: erro (atrasada), atencao (vence em 7 dias), sucesso (concluída).</summary>
    public string Nivel => o.Status == "concluida" ? "sucesso"
        : o.Situacao == "atrasada" ? "erro"
        : o.Situacao == "vence_em_breve" ? "atencao" : "";
    public override string ToString() => $"{Nome}, {Empresa}, vence {Vencimento}, {Situacao}";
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
    /// <summary>Com problema, bloqueado pelo antivírus ou aguardando identificação: linha em negrito.</summary>
    public bool Atencao => d.Verificacao is "infectado" or "rejeitado" || d.Status is "com_problema" or "pendente_resolucao" or "aguardando_identificacao";
    /// <summary>Cor do texto do status: erro (ameaça, recusado, com problema), atencao (aguardando), sucesso (limpo).</summary>
    public string Nivel => d.Verificacao is "infectado" or "rejeitado" || d.Status is "com_problema" or "pendente_resolucao" ? "erro"
        : d.Verificacao is "indisponivel" or "pendente" || d.Status == "aguardando_identificacao" ? "atencao"
        : d.Verificacao == "limpo" ? "sucesso" : "";
    public override string ToString() => $"{Nome}, {Empresa}, {Status}";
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
    public override string ToString() => $"{RazaoSocial}, CNPJ {Cnpj}";
}
