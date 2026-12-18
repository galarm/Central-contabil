namespace CentralContabil.Dominio.Contratos;

// Formato das mensagens trocadas entre o aplicativo e o servidor (JSON).
// Datas: "AAAA-MM-DD"; competências: "AAAA-MM"; momentos: DateTime em UTC.

public sealed record Erro(string Mensagem);

// ---------------------------------------------------------------- sessão e usuários
public sealed record PedidoLogin(string Email, string Senha);
public sealed record UsuarioDto(Guid Id, string Nome, string Email, string Perfil, bool Ativo = true)
{
    public bool EhAdmin => Perfil == "admin";
}
public sealed record RespostaLogin(string Token, UsuarioDto Usuario);
public sealed record PedidoTrocarSenha(string Atual, string Nova);
public sealed record PedidoNovoUsuario(string Nome, string Email, string Perfil, string Senha);
public sealed record PedidoAlterarUsuario(string Perfil, bool Ativo);
public sealed record PedidoRedefinirSenha(string Senha);
public sealed record OpcaoUsuario(Guid Id, string Nome, string Perfil);

// ---------------------------------------------------------------- empresas
public sealed record EmpresaResumo(Guid Id, string RazaoSocial, string? NomeFantasia, string Cnpj, string? CodigoDominio,
    string Situacao, string? RegimeAtual, string? Responsaveis);
public sealed record OpcaoEmpresa(Guid Id, string RazaoSocial, string Cnpj);
public sealed record EmpresaDados(string RazaoSocial, string? NomeFantasia, string Cnpj, string? CodigoDominio,
    string Situacao, string? Observacoes);
public sealed record PedidoNovaEmpresa(EmpresaDados Dados, string Regime, string RegimeInicio);
public sealed record PeriodoRegimeDto(Guid Id, string Regime, string Inicio, string? Fim);
public sealed record ContatoDto(Guid Id, string Nome, string? Telefone, string? Email, string? PodeEnviar, bool Ativo);
public sealed record PedidoNovoContato(string Nome, string? Telefone, string? Email, string? PodeEnviar);
public sealed record AcessoDto(Guid Id, Guid UsuarioId, string Nome, string Tipo, string Area);
public sealed record EmpresaDetalhe(Guid Id, EmpresaDados Dados, DateTime CriadoEm, string? RegimeAtual,
    List<PeriodoRegimeDto> Regimes, List<ContatoDto> Contatos, List<AcessoDto> Acessos);
public sealed record PedidoMudarRegime(string Regime, string Inicio);
public sealed record PedidoAtribuir(List<Guid> EmpresaIds, Guid UsuarioId, string Tipo, string Area);
public sealed record Criado(Guid Id);

// ---------------------------------------------------------------- atividades
public sealed record AtividadeDto(long Id, DateTime CriadoEm, string? UsuarioNome, string Acao, string Entidade,
    string Descricao, string? Antes, string? Depois);

// ---------------------------------------------------------------- documentos
public sealed record DocumentoResumo(Guid Id, string NomeOriginal, string Tipo, string? Competencia, string Status,
    string Verificacao, string CanalOrigem, Guid? DuplicadoDe, DateTime CriadoEm, Guid? EmpresaId, string? EmpresaNome,
    string CriadoPorNome);
public sealed record DocumentoIgual(Guid Id, string NomeOriginal, DateTime CriadoEm);
public sealed record DocumentoDetalhe(Guid Id, Guid? EmpresaId, string? EmpresaNome, string Tipo, string? Competencia,
    string CanalOrigem, string? EnviadoPor, string NomeOriginal, long Tamanho, string? Mime, string Sha256,
    Guid? DuplicadoDe, string Local, string Verificacao, string? VerificacaoDetalhe, string Status, string? Observacao,
    string CriadoPorNome, DateTime CriadoEm, List<string> ProximosStatus, List<DocumentoIgual> Iguais);
public sealed record ResultadoEnvio(Guid DocumentoId, string Verificacao, string Mensagem, Guid? DuplicadoId, string? DuplicadoDescricao);
public sealed record PedidoStatus(string Status, string? Comentario);
public sealed record PedidoTriagem(Guid EmpresaId, string? Tipo, string? Competencia);
public sealed record PedidoDadosDocumento(string Tipo, string? Competencia, string? Observacao);

// ---------------------------------------------------------------- obrigações
public sealed record RegraDto(Guid Id, string Nome, string Tipo, List<string> Regimes, int DiaVencimento,
    int MesesAposCompetencia, string AjusteDiaUtil, string VigenciaInicio, string? VigenciaFim, bool Ativa, string? Descricao);
public sealed record DadosRegra(string Nome, string Tipo, List<string> Regimes, int DiaVencimento, int MesesAposCompetencia,
    string AjusteDiaUtil, string VigenciaInicio, string? VigenciaFim, bool Ativa, string? Descricao);
public sealed record ObrigacaoDto(Guid Id, string Competencia, string Vencimento, string Status, DateTime? ConcluidaEm,
    Guid EmpresaId, string EmpresaNome, string Nome, string Tipo, Guid? ResponsavelId, string? Responsavel,
    string? ConcluidaPor, string Situacao);
public sealed record PedidoGerar(string Competencia);
public sealed record ResultadoGeracao(int Criadas, int Existentes, List<string> SemRegime);
public sealed record PedidoResponsavel(Guid? ResponsavelId);
public sealed record ResumoResponsavel(Guid? ResponsavelId, string Responsavel, int Pendentes, int Atrasadas, int Semana);

// ---------------------------------------------------------------- painel
public sealed record EmpresaPendencia(Guid Id, string RazaoSocial, int Atrasadas, int Semana, int Documentos);
public sealed record Painel(int Atrasadas, int Semana, int Triagem, int Problemas, int EmpresasSemResponsavel,
    List<ObrigacaoDto> ListaAtrasadas, List<ObrigacaoDto> ListaSemana, List<DocumentoResumo> Recentes,
    List<DocumentoResumo> TriagemEProblemas, List<EmpresaPendencia> ComPendencia, List<ResumoResponsavel> PorResponsavel,
    List<AtividadeDto> Atividades);

// ---------------------------------------------------------------- simulação CBS/IBS (Simples Nacional)
// A Central só SIMULA: chama a calculadora oficial da Receita (rodando à parte) e guarda o histórico.
// Os dados da operação vão como JSON no formato documentado no Swagger da calculadora; a Central não inventa campos.
public sealed record EstadoCalculadora(bool Configurada, bool Ligada, string Mensagem, string? VersaoApp, string? VersaoBanco);
public sealed record PedidoSimulacao(System.Text.Json.JsonElement Operacao);
public sealed record DescricaoErroCalculadora(string Codigo, string Titulo, string Descricao);
public sealed record SimulacaoResumo(Guid Id, Guid EmpresaId, DateTime CriadoEm, string UsuarioNome, string DataFatoGerador,
    string TpDoc, string Situacao, decimal? TotalCbs, decimal? TotalIbs, string? VersaoCalculadora, string? VersaoBancoCalculadora);
public sealed record SimulacaoDetalhe(SimulacaoResumo Resumo, string EmpresaNome, string DadosEnviados, string Resultado,
    int HttpStatus, List<DescricaoErroCalculadora> Erros);

// ---------------- importação de empresas por planilha
/// <summary>Planilha enviada para a prévia (o conteúdo vai em base64).</summary>
public sealed record PedidoPreviaImportacao(string NomeArquivo, string ConteudoBase64);

/// <summary>
/// Uma linha da planilha. Os campos de texto são os da planilha (como vieram);
/// RegimeCodigo, DesdeData e ResponsavelId são o que a Central entendeu.
/// </summary>
public sealed record LinhaImportacao(
    int Linha, string RazaoSocial, string Cnpj, string Regime, string Desde, string? CodigoDominio, string? Responsavel,
    string? RegimeCodigo, string? DesdeData, Guid? ResponsavelId, string? ResponsavelNome,
    List<string> Erros, List<string> Avisos)
{
    public bool Pronta => Erros.Count == 0;
}

public sealed record PreviaImportacao(string NomeArquivo, List<LinhaImportacao> Linhas);

/// <summary>Só as linhas que o usuário marcou. O servidor valida tudo de novo antes de gravar.</summary>
public sealed record PedidoConfirmarImportacao(string NomeArquivo, List<LinhaImportacao> Linhas);

/// <summary>Se alguma linha confirmada tiver erro agora, nada é gravado (Importadas = 0) e ela volta em Recusadas.</summary>
public sealed record ResultadoImportacao(int Importadas, List<LinhaImportacao> Recusadas);

// ---------------- feriados
public sealed record FeriadoDto(Guid Id, string Data, string Nome, string Abrangencia, string? Uf, string? Municipio);
public sealed record FeriadoDados(string Data, string Nome, string Abrangencia, string? Uf, string? Municipio);
/// <summary>Depois de salvar ou excluir um feriado: quantas obrigações pendentes tiveram o vencimento recalculado.</summary>
public sealed record ResultadoFeriado(Guid? Id, int VencimentosRecalculados);

// ---------------- alíquotas efetivas de CBS/IBS por empresa e competência
/// <summary>Percentuais de um anexo (ex.: 1.1612 = 1,1612%). Nos anexos III a V pode haver o par "sem redistribuição do ISS".</summary>
public sealed record AliquotaAnexo(string Anexo, decimal? Cbs, decimal? Ibs, decimal? CbsSemIss, decimal? IbsSemIss);
public sealed record AliquotasEfetivasDados(bool FatorR, bool ImpedimentoSublimite, List<AliquotaAnexo> Anexos);
public sealed record AliquotasEfetivasDto(Guid EmpresaId, string Competencia, bool FatorR, bool ImpedimentoSublimite,
    List<AliquotaAnexo> Anexos, string AtualizadoPor, DateTime AtualizadoEm);
/// <summary>Resposta da consulta: as alíquotas da competência pedida ou, se não houver, as da anterior mais recente (Aliquotas = null se nenhuma).</summary>
public sealed record AliquotasParaCompetencia(string CompetenciaPedida, AliquotasEfetivasDto? Aliquotas);
