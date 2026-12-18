using System.Text;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Antivirus;
using CentralContabil.Servidor.Infra;
using CentralContabil.Servidor.Servicos;
using Microsoft.AspNetCore.Http.Features;
using Npgsql;

Console.OutputEncoding = Encoding.UTF8;

Ambiente amb;
try { amb = Ambiente.Carregar(); }
catch (Exception e) { Console.Error.WriteLine($"✖ {e.Message}"); return 1; }

// ----------------------------------------------------------------- comandos de manutenção
var comando = args.FirstOrDefault(a => !a.StartsWith('-'));
if (comando is not null)
{
    try
    {
        switch (comando)
        {
            case "criar-banco":
                Console.WriteLine(await Migrador.CriarBancoAsync(amb.ConexaoBanco) ? "✔ Banco principal criado." : "- Banco principal já existe.");
                if (amb.ConexaoBancoTeste is not null)
                    Console.WriteLine(await Migrador.CriarBancoAsync(amb.ConexaoBancoTeste) ? "✔ Banco de testes criado." : "- Banco de testes já existe.");
                return 0;
            case "remover-versao-antiga":
                Console.WriteLine(await Migrador.RemoverVersaoAntigaAsync(amb.ConexaoBanco)
                    ? "✔ Tabelas da versão antiga removidas do banco principal." : "- O banco principal não tem a versão antiga.");
                if (amb.ConexaoBancoTeste is not null && await Migrador.RemoverVersaoAntigaAsync(amb.ConexaoBancoTeste))
                    Console.WriteLine("✔ Tabelas da versão antiga removidas do banco de testes.");
                return 0;
            case "migrar":
                var novas = await Migrador.AplicarAsync(amb.ConexaoBanco);
                Console.WriteLine(novas.Count == 0 ? "- Nenhuma migração pendente." : $"✔ Migrações aplicadas: {string.Join(", ", novas)}");
                return 0;
            case "seed":
            {
                await using var fonte = NpgsqlDataSource.Create(amb.ConexaoBanco);
                var bdSeed = new Bd(fonte);
                var relogioSeed = new Relogio(amb.FusoHorario);
                await Seed.ExecutarAsync(amb, bdSeed, new EmpresasServico(bdSeed, relogioSeed), new ObrigacoesServico(bdSeed, relogioSeed), Console.WriteLine);
                Console.WriteLine("Pronto.");
                return 0;
            }
            case "backup":
                return Backup.Fazer(amb, args.SkipWhile(a => a != "backup").Skip(1).FirstOrDefault());
            case "backup-diario":
                return Backup.BackupDiario(amb, Path.Combine("backups", "diario"),
                    amb.Valores.TryGetValue("BACKUP_COPIA_DIR", out var fora) && fora.Trim() != "" ? fora.Trim() : null);
            case "restaurar":
                var pastaBackup = args.SkipWhile(a => a != "restaurar").Skip(1).FirstOrDefault();
                if (pastaBackup is null) { Console.Error.WriteLine("Informe a pasta do backup."); return 1; }
                return Backup.Restaurar(amb, pastaBackup);
            case "copiar-banco":
            {
                var arq = args.SkipWhile(a => a != "copiar-banco").Skip(1).FirstOrDefault();
                if (arq is null) { Console.Error.WriteLine("Informe o arquivo da cópia."); return 1; }
                return Backup.CopiarBanco(amb, arq);
            }
            case "limpar-copias":
            {
                // limpar-copias [--bancos N] [--arquivos N] [--pasta P]  (padrão: 3 bancos, 10 arquivos, backups\antes-de-atualizar)
                string? Opcao(string nome) => args.SkipWhile(a => a != nome).Skip(1).FirstOrDefault();
                var nb = int.TryParse(Opcao("--bancos"), out var x) ? x : 3;
                var na = int.TryParse(Opcao("--arquivos"), out var y) ? y : 10;
                var pasta = Opcao("--pasta") ?? Path.Combine("backups", "antes-de-atualizar");
                return await Backup.LimparCopiasAsync(amb, pasta, nb, na);
            }
            case "voltar-banco":
            {
                var arq = args.SkipWhile(a => a != "voltar-banco").Skip(1).FirstOrDefault();
                if (arq is null) { Console.Error.WriteLine("Informe o arquivo da cópia."); return 1; }
                return await Backup.VoltarBancoAsync(amb, arq);
            }
            default:
                Console.Error.WriteLine($"Comando desconhecido: {comando}. Use: criar-banco, migrar, seed, backup, restaurar, remover-versao-antiga, copiar-banco, voltar-banco, limpar-copias, backup-diario.");
                return 1;
        }
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"✖ {e.Message}");
        if (e is NpgsqlException && e.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
            Console.Error.WriteLine("  Confira a senha do usuário postgres no DATABASE_URL do .env.");
        return 1;
    }
}

// ----------------------------------------------------------------- servidor
await Migrador.AplicarAsync(amb.ConexaoBanco); // garante o banco atualizado antes de atender

var builder = WebApplication.CreateBuilder(args);
var certificado = Certificado.ObterOuCriar(amb.PastaDados, amb.Porta);
builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = (amb.MaxUploadMb + 2) * 1024L * 1024L;
    k.ListenAnyIP(amb.Porta, l => l.UseHttps(certificado));
});
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = (amb.MaxUploadMb + 1) * 1024L * 1024L);
builder.Services.AddSingleton(amb);
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(amb.ConexaoBanco));
builder.Services.AddSingleton<Bd>();
builder.Services.AddSingleton(new Relogio(amb.FusoHorario));
builder.Services.AddSingleton(new Armazenamento(amb.PastaArmazenamento));
builder.Services.AddSingleton<Func<IAntivirus>>(_ => () => amb.Antivirus == "teste-eicar"
    ? (IAntivirus)new TesteEicarAntivirus()
    : new DefenderAntivirus(DefenderAntivirus.Localizar(amb.DefenderCaminho)));
builder.Services.AddSingleton<UsuariosServico>();
builder.Services.AddSingleton<EmpresasServico>();
builder.Services.AddSingleton<DocumentosServico>();
builder.Services.AddSingleton<ObrigacoesServico>();
builder.Services.AddSingleton<AtividadesServico>();
builder.Services.AddSingleton<PainelServico>();
builder.Services.AddSingleton<ICalculadoraSimples>(new CalculadoraHttp(amb.CalculadoraUrl));
builder.Services.AddSingleton<SimulacoesServico>();
builder.Services.AddSingleton<ImportacaoEmpresasServico>();
builder.Services.AddSingleton<FeriadosServico>();
builder.Services.AddSingleton<AliquotasServico>();

var app = builder.Build();
var log = app.Logger;

// Erros esperados viram mensagens para o usuário; os inesperados são registrados (sem dados sensíveis).
app.Use(async (ctx, next) =>
{
    try { await next(ctx); }
    catch (Exception e)
    {
        var (codigo, msg) = e switch
        {
            ErroValidacao => (400, e.Message),
            ErroAcesso => (403, e.Message),
            NaoEncontrado => (404, e.Message),
            CalculadoraIndisponivel => (503, e.Message),
            BadHttpRequestException => (400, "Pedido inválido."),
            _ => (500, "Ocorreu um erro inesperado no servidor. Tente novamente ou avise o administrador."),
        };
        if (codigo == 500) log.LogError("Erro inesperado em {Caminho}: {Mensagem}", ctx.Request.Path, e.Message);
        if (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = codigo;
            await ctx.Response.WriteAsJsonAsync(new Erro(msg));
        }
    }
});

app.MapGet("/", () => Results.Text("Central Contábil — servidor no ar. Use o aplicativo para entrar."));

app.MapPost("/api/sessao/entrar", async (PedidoLogin p, HttpContext h, UsuariosServico s) =>
{
    var (token, u) = await s.EntrarAsync(p.Email, p.Senha, h.Connection.RemoteIpAddress?.ToString() ?? "?");
    return Results.Ok(new RespostaLogin(token, new UsuarioDto(u.Id, u.Nome, u.Email, u.Perfil)));
});

// Tudo abaixo exige sessão válida ("Authorization: Bearer <token>").
var api = app.MapGroup("/api").AddEndpointFilter(async (ctx, next) =>
{
    var h = ctx.HttpContext;
    var auth = h.Request.Headers.Authorization.ToString();
    if (!auth.StartsWith("Bearer ", StringComparison.Ordinal)) return Results.Json(new Erro("Faça login."), statusCode: 401);
    var u = await h.RequestServices.GetRequiredService<UsuariosServico>().PorTokenAsync(auth[7..].Trim());
    if (u is null) return Results.Json(new Erro("Sua sessão expirou. Entre de novo."), statusCode: 401);
    h.Items["usuario"] = u;
    return await next(ctx);
});
static UsuarioLogado U(HttpContext h) => (UsuarioLogado)h.Items["usuario"]!;
static Guid? G(string? s) => Guid.TryParse(s, out var g) ? g : null;

// ---------------- sessão e usuários
api.MapPost("/sessao/sair", async (HttpContext h, UsuariosServico s) =>
{
    await s.SairAsync(h.Request.Headers.Authorization.ToString()[7..].Trim());
    return Results.NoContent();
});
api.MapGet("/eu", (HttpContext h) => { var u = U(h); return new UsuarioDto(u.Id, u.Nome, u.Email, u.Perfil); });
api.MapPost("/eu/senha", async (PedidoTrocarSenha p, HttpContext h, UsuariosServico s) => { await s.TrocarMinhaSenhaAsync(U(h), p); return Results.NoContent(); });
api.MapGet("/usuarios", (HttpContext h, UsuariosServico s) => s.ListarAsync(U(h)));
api.MapGet("/usuarios/ativos", (HttpContext h, UsuariosServico s) => s.AtivosAsync(U(h)));
api.MapPost("/usuarios", async (PedidoNovoUsuario p, HttpContext h, UsuariosServico s) => new Criado(await s.CriarAsync(U(h), p)));
api.MapPut("/usuarios/{id:guid}", async (Guid id, PedidoAlterarUsuario p, HttpContext h, UsuariosServico s) => { await s.AlterarAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/usuarios/{id:guid}/senha", async (Guid id, PedidoRedefinirSenha p, HttpContext h, UsuariosServico s) => { await s.RedefinirSenhaAsync(U(h), id, p.Senha); return Results.NoContent(); });

// ---------------- painel e atividades
api.MapGet("/painel", (HttpContext h, PainelServico s) => s.ObterAsync(U(h)));
api.MapGet("/atividades", (string? busca, string? entidade, HttpContext h, AtividadesServico s) => s.RecentesAsync(U(h), 300, busca, entidade));

// ---------------- empresas, carteira, contatos
api.MapGet("/empresas", (string? busca, string? regime, string? situacao, string? responsavel, HttpContext h, EmpresasServico s) =>
    s.ListarAsync(U(h), busca, regime, situacao, responsavel));
api.MapGet("/empresas/opcoes", (HttpContext h, EmpresasServico s) => s.OpcoesAsync(U(h)));
api.MapGet("/empresas/{id:guid}", (Guid id, HttpContext h, EmpresasServico s) => s.ObterAsync(U(h), id));
api.MapGet("/empresas/{id:guid}/linha-do-tempo", (Guid id, HttpContext h, EmpresasServico s) => s.LinhaDoTempoAsync(U(h), id));
api.MapPost("/empresas", async (PedidoNovaEmpresa p, HttpContext h, EmpresasServico s) => new Criado(await s.CriarAsync(U(h), p)));
api.MapPut("/empresas/{id:guid}", async (Guid id, EmpresaDados p, HttpContext h, EmpresasServico s) => { await s.AtualizarAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/empresas/{id:guid}/regime", async (Guid id, PedidoMudarRegime p, HttpContext h, EmpresasServico s) => { await s.MudarRegimeAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/empresas/{id:guid}/contatos", async (Guid id, PedidoNovoContato p, HttpContext h, EmpresasServico s) => { await s.AdicionarContatoAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/contatos/{id:guid}/alternar", async (Guid id, HttpContext h, EmpresasServico s) => { await s.AlternarContatoAsync(U(h), id); return Results.NoContent(); });
// alíquotas efetivas de CBS/IBS (quem tem a empresa na carteira)
api.MapGet("/empresas/{id:guid}/aliquotas", async (Guid id, string competencia, HttpContext h, AliquotasServico s) =>
    new AliquotasParaCompetencia(competencia, await s.ObterAsync(U(h), id, competencia)));
api.MapGet("/empresas/{id:guid}/aliquotas/historico", (Guid id, HttpContext h, AliquotasServico s) => s.ListarAsync(U(h), id));
api.MapPut("/empresas/{id:guid}/aliquotas/{competencia}", (Guid id, string competencia, AliquotasEfetivasDados d, HttpContext h, AliquotasServico s) =>
    s.SalvarAsync(U(h), id, competencia, d));
// feriados (todos veem; só o administrador altera)
api.MapGet("/feriados", (int? ano, FeriadosServico s) => s.ListarAsync(ano));
api.MapPost("/feriados", (FeriadoDados d, HttpContext h, FeriadosServico s) => s.SalvarAsync(U(h), null, d));
api.MapPut("/feriados/{id:guid}", (Guid id, FeriadoDados d, HttpContext h, FeriadosServico s) => s.SalvarAsync(U(h), id, d));
api.MapDelete("/feriados/{id:guid}", (Guid id, HttpContext h, FeriadosServico s) => s.ExcluirAsync(U(h), id));
// importação por planilha: prévia (não grava) e confirmação (grava só as linhas marcadas)
api.MapGet("/empresas/importacao/modelo", () =>
    Results.File(ImportacaoEmpresasServico.Modelo(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "modelo-importacao-empresas.xlsx"));
api.MapPost("/empresas/importacao/previa", (PedidoPreviaImportacao p, HttpContext h, ImportacaoEmpresasServico s) => s.PreviaAsync(U(h), p));
api.MapPost("/empresas/importacao/confirmar", (PedidoConfirmarImportacao p, HttpContext h, ImportacaoEmpresasServico s) => s.ConfirmarAsync(U(h), p));
api.MapPost("/carteira", async (PedidoAtribuir p, HttpContext h, EmpresasServico s) => { await s.AtribuirAsync(U(h), p); return Results.NoContent(); });
api.MapDelete("/acessos/{id:guid}", async (Guid id, HttpContext h, EmpresasServico s) => { await s.RemoverAcessoAsync(U(h), id); return Results.NoContent(); });

// ---------------- documentos
api.MapGet("/documentos", (string? empresa, string? competencia, string? tipo, string? status, string? nome, bool? semEmpresa, HttpContext h, DocumentosServico s) =>
    s.ListarAsync(U(h), G(empresa), competencia, tipo, status, nome, semEmpresa ?? false));
api.MapPost("/documentos", async (HttpRequest req, DocumentosServico s) =>
{
    if (!req.HasFormContentType) throw new ErroValidacao("Envie o arquivo pelo aplicativo.");
    var form = await req.ReadFormAsync();
    var arquivo = form.Files.GetFile("arquivo") ?? throw new ErroValidacao("Escolha um arquivo.");
    using var ms = new MemoryStream();
    await arquivo.CopyToAsync(ms);
    string? Campo(string n) => form.TryGetValue(n, out var v) ? v.ToString() : null;
    return await s.EnviarAsync(U(req.HttpContext), arquivo.FileName, ms.ToArray(),
        new DadosEnvio(G(Campo("empresaId")), Campo("tipo") ?? "", Campo("competencia"), Campo("canalOrigem") ?? "", Campo("enviadoPor"), Campo("observacao")));
});
api.MapGet("/documentos/{id:guid}", (Guid id, HttpContext h, DocumentosServico s) => s.ObterAsync(U(h), id));
api.MapGet("/documentos/{id:guid}/linha-do-tempo", (Guid id, HttpContext h, DocumentosServico s) => s.LinhaDoTempoAsync(U(h), id));
api.MapPost("/documentos/{id:guid}/status", async (Guid id, PedidoStatus p, HttpContext h, DocumentosServico s) => { await s.MudarStatusAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/documentos/{id:guid}/triagem", async (Guid id, PedidoTriagem p, HttpContext h, DocumentosServico s) => { await s.TriarAsync(U(h), id, p); return Results.NoContent(); });
api.MapPut("/documentos/{id:guid}", async (Guid id, PedidoDadosDocumento p, HttpContext h, DocumentosServico s) => { await s.AtualizarDadosAsync(U(h), id, p); return Results.NoContent(); });
api.MapPost("/documentos/{id:guid}/verificar-novamente", async (Guid id, HttpContext h, DocumentosServico s) => { await s.VerificarNovamenteAsync(U(h), id); return Results.NoContent(); });
api.MapGet("/documentos/{id:guid}/arquivo", async (Guid id, HttpContext h, DocumentosServico s) =>
{
    var (conteudo, nome, mime) = await s.ArquivoAsync(U(h), id);
    h.Response.Headers["X-Content-Type-Options"] = "nosniff";
    h.Response.Headers.CacheControl = "private, no-store";
    return Results.File(conteudo, mime, nome);
});

// ---------------- obrigações
api.MapGet("/regras", (ObrigacoesServico s) => s.RegrasAsync());
api.MapPost("/regras", async (DadosRegra p, HttpContext h, ObrigacoesServico s) => new Criado(await s.SalvarRegraAsync(U(h), null, p)));
api.MapPut("/regras/{id:guid}", async (Guid id, DadosRegra p, HttpContext h, ObrigacoesServico s) => { await s.SalvarRegraAsync(U(h), id, p); return Results.NoContent(); });
api.MapGet("/obrigacoes", (string? competencia, string? empresa, string? situacao, string? responsavel, HttpContext h, ObrigacoesServico s) =>
    s.ListarAsync(U(h), competencia, G(empresa), situacao, G(responsavel)));
api.MapPost("/obrigacoes/gerar", (PedidoGerar p, HttpContext h, ObrigacoesServico s) => s.GerarAsync(U(h), p.Competencia));
api.MapPost("/obrigacoes/{id:guid}/concluir", async (Guid id, HttpContext h, ObrigacoesServico s) => { await s.ConcluirAsync(U(h), id); return Results.NoContent(); });
api.MapPost("/obrigacoes/{id:guid}/reabrir", async (Guid id, HttpContext h, ObrigacoesServico s) => { await s.ReabrirAsync(U(h), id); return Results.NoContent(); });
api.MapPut("/obrigacoes/{id:guid}/responsavel", async (Guid id, PedidoResponsavel p, HttpContext h, ObrigacoesServico s) => { await s.MudarResponsavelAsync(U(h), id, p.ResponsavelId); return Results.NoContent(); });

// ---------------- simulação CBS/IBS (calculadora da Receita; o aplicativo nunca fala com ela direto)
api.MapGet("/simulacoes/calculadora", (SimulacoesServico s) => s.EstadoAsync());
api.MapGet("/simulacoes/empresas", (HttpContext h, SimulacoesServico s) => s.EmpresasAsync(U(h)));
api.MapGet("/simulacoes/{id:guid}", (Guid id, HttpContext h, SimulacoesServico s) => s.ObterAsync(U(h), id));
api.MapGet("/empresas/{id:guid}/simulacoes", (Guid id, HttpContext h, SimulacoesServico s) => s.ListarAsync(U(h), id));
api.MapPost("/empresas/{id:guid}/simulacoes", (Guid id, PedidoSimulacao p, HttpContext h, SimulacoesServico s) => s.SimularAsync(U(h), id, p.Operacao));

Console.WriteLine("================================================================");
Console.WriteLine($" Central Contábil — servidor no ar na porta {amb.Porta} (HTTPS)");
Console.WriteLine($" Antivírus: {(amb.Antivirus == "teste-eicar" ? "SIMULADOR DE TESTE" : "Microsoft Defender")}");
Console.WriteLine($" Calculadora CBS/IBS: {amb.CalculadoraUrl ?? "não configurada (CALCULADORA_URL no .env)"}");
Console.WriteLine($" Impressão do certificado: {Certificado.Impressao(certificado)}");
Console.WriteLine(" Deixe esta janela aberta. Para desligar: feche a janela ou Ctrl+C.");
Console.WriteLine("================================================================");
await app.RunAsync();
return 0;
