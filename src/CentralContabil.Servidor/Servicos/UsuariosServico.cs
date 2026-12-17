using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

public sealed class UsuariosServico(Bd bd)
{
    private static readonly TimeSpan DuracaoSessao = TimeSpan.FromHours(10);
    private const int TentativasMax = 5;
    private static readonly TimeSpan Bloqueio = TimeSpan.FromMinutes(15);
    private static readonly ConcurrentDictionary<string, (int Quantidade, DateTime Ate)> Falhas = new();
    private static readonly Lazy<string> HashFalso = new(() => Senha.GerarHash(Convert.ToHexString(RandomNumberGenerator.GetBytes(16))));

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private static UsuarioLogado LerLogado(NpgsqlDataReader r) =>
        new(r.Ler<Guid>("id"), r.Ler<string>("nome"), r.Ler<string>("email"), r.Ler<string>("perfil"));

    // ------------------------------------------------ login com limite de tentativas
    public async Task<(string Token, UsuarioLogado Usuario)> EntrarAsync(string emailBruto, string senha, string origem)
    {
        var email = (emailBruto ?? "").Trim().ToLowerInvariant();
        if (Falhas.TryGetValue(email, out var f) && f.Quantidade >= TentativasMax && f.Ate > DateTime.UtcNow)
            throw new ErroValidacao("Muitas tentativas erradas. Aguarde 15 minutos e tente de novo.");

        await using var c = await bd.AbrirAsync();
        var linha = await c.PrimeiroAsync("SELECT id, nome, email, perfil, ativo, senha_hash FROM usuarios WHERE email = @email",
            r => new { U = LerLogado(r), Ativo = r.Ler<bool>("ativo"), Hash = r.Ler<string>("senha_hash") }, new { email });
        // Sempre confere um hash, mesmo sem usuário, para não revelar quais e-mails existem.
        var ok = Senha.Conferir(senha ?? "", linha?.Hash ?? HashFalso.Value);
        if (linha is null || !ok || !linha.Ativo)
        {
            Falhas.AddOrUpdate(email, _ => (1, DateTime.UtcNow + Bloqueio),
                (_, a) => a.Ate < DateTime.UtcNow ? (1, DateTime.UtcNow + Bloqueio) : (a.Quantidade + 1, a.Ate));
            throw new ErroValidacao("E-mail ou senha incorretos.");
        }
        Falhas.TryRemove(email, out _);

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        await c.ExecutarAsync("DELETE FROM sessoes WHERE expira_em < now()");
        await c.ExecutarAsync("INSERT INTO sessoes (id, usuario_id, expira_em) VALUES (@id, @u, @expira)",
            new { id = HashToken(token), u = linha.U.Id, expira = DateTime.UtcNow + DuracaoSessao });
        await Registro.GravarAsync(c, linha.U, new("sessao.login", "sessao", $"{linha.U.Nome} entrou no sistema ({origem}).", linha.U.Id.ToString()));
        return (token, linha.U);
    }

    public async Task<UsuarioLogado?> PorTokenAsync(string token)
    {
        await using var c = await bd.AbrirAsync();
        return await c.PrimeiroAsync("""
            SELECT u.id, u.nome, u.email, u.perfil FROM sessoes s JOIN usuarios u ON u.id = s.usuario_id
            WHERE s.id = @id AND s.expira_em > now() AND u.ativo
            """, LerLogado, new { id = HashToken(token) });
    }

    public async Task SairAsync(string token)
    {
        await using var c = await bd.AbrirAsync();
        await c.ExecutarAsync("DELETE FROM sessoes WHERE id = @id", new { id = HashToken(token) });
    }

    // ------------------------------------------------ gestão (admin)
    public async Task<List<UsuarioDto>> ListarAsync(UsuarioLogado u)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync("SELECT id, nome, email, perfil, ativo FROM usuarios ORDER BY nome",
            r => new UsuarioDto(r.Ler<Guid>("id"), r.Ler<string>("nome"), r.Ler<string>("email"), r.Ler<string>("perfil"), r.Ler<bool>("ativo")));
    }

    public async Task<List<OpcaoUsuario>> AtivosAsync(UsuarioLogado u)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync("SELECT id, nome, perfil FROM usuarios WHERE ativo ORDER BY nome",
            r => new OpcaoUsuario(r.Ler<Guid>("id"), r.Ler<string>("nome"), r.Ler<string>("perfil")));
    }

    public async Task<Guid> CriarAsync(UsuarioLogado u, PedidoNovoUsuario p)
    {
        Acesso.ExigirAdmin(u);
        var nome = (p.Nome ?? "").Trim();
        var email = (p.Email ?? "").Trim().ToLowerInvariant();
        if (nome.Length < 2) throw new ErroValidacao("Informe o nome.");
        if (!email.Contains('@') || email.Length < 5) throw new ErroValidacao("E-mail inválido.");
        if (p.Perfil is not ("admin" or "colaborador")) throw new ErroValidacao("Perfil inválido.");
        if (Senha.Problema(p.Senha) is { } prob) throw new ErroValidacao(prob);
        await using var c = await bd.AbrirAsync();
        if (await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM usuarios WHERE email = @email)", new { email }))
            throw new ErroValidacao("Já existe um usuário com este e-mail.");
        await using var tx = await c.BeginTransactionAsync();
        var id = await c.EscalarAsync<Guid>("INSERT INTO usuarios (nome, email, perfil, senha_hash) VALUES (@nome, @email, @perfil, @hash) RETURNING id",
            new { nome, email, perfil = p.Perfil, hash = Senha.GerarHash(p.Senha) }, tx);
        await Registro.GravarAsync(c, u, new("usuario.criado", "usuario", $"Usuário {nome} ({p.Perfil}) criado.", id.ToString(),
            Depois: new Dictionary<string, object?> { ["nome"] = nome, ["email"] = email, ["perfil"] = p.Perfil }), tx);
        await tx.CommitAsync();
        return id;
    }

    public async Task AlterarAsync(UsuarioLogado u, Guid id, PedidoAlterarUsuario p)
    {
        Acesso.ExigirAdmin(u);
        if (p.Perfil is not ("admin" or "colaborador")) throw new ErroValidacao("Perfil inválido.");
        if (id == u.Id && (!p.Ativo || p.Perfil == "colaborador"))
            throw new ErroValidacao("Você não pode desativar nem rebaixar o seu próprio usuário.");
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        var antes = await c.PrimeiroAsync("SELECT nome, perfil, ativo FROM usuarios WHERE id = @id", Registro.Linha, new { id }, tx)
                    ?? throw new NaoEncontrado("Usuário não encontrado.");
        await c.ExecutarAsync("UPDATE usuarios SET perfil = @perfil, ativo = @ativo, atualizado_em = now() WHERE id = @id",
            new { id, perfil = p.Perfil, ativo = p.Ativo }, tx);
        // Usuário desativado perde as sessões abertas na hora.
        if (!p.Ativo) await c.ExecutarAsync("DELETE FROM sessoes WHERE usuario_id = @id", new { id }, tx);
        var dif = Auditoria.Diferenca(antes, new Dictionary<string, object?> { ["nome"] = antes["nome"], ["perfil"] = p.Perfil, ["ativo"] = p.Ativo });
        if (dif.Mudou)
            await Registro.GravarAsync(c, u, new("usuario.alterado", "usuario", $"Usuário {antes["nome"]} alterado.", id.ToString(), Antes: dif.Antes, Depois: dif.Depois), tx);
        await tx.CommitAsync();
    }

    public async Task RedefinirSenhaAsync(UsuarioLogado u, Guid id, string senha)
    {
        Acesso.ExigirAdmin(u);
        if (Senha.Problema(senha) is { } prob) throw new ErroValidacao(prob);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        var nome = await c.EscalarAsync<string>("UPDATE usuarios SET senha_hash = @hash, atualizado_em = now() WHERE id = @id RETURNING nome",
            new { id, hash = Senha.GerarHash(senha) }, tx) ?? throw new NaoEncontrado("Usuário não encontrado.");
        await c.ExecutarAsync("DELETE FROM sessoes WHERE usuario_id = @id", new { id }, tx);
        await Registro.GravarAsync(c, u, new("usuario.senha_redefinida", "usuario", $"Senha de {nome} redefinida pelo administrador.", id.ToString()), tx);
        await tx.CommitAsync();
    }

    public async Task TrocarMinhaSenhaAsync(UsuarioLogado u, PedidoTrocarSenha p)
    {
        await using var c = await bd.AbrirAsync();
        var hash = await c.EscalarAsync<string>("SELECT senha_hash FROM usuarios WHERE id = @id", new { id = u.Id });
        if (hash is null || !Senha.Conferir(p.Atual ?? "", hash)) throw new ErroValidacao("A senha atual não confere.");
        if (Senha.Problema(p.Nova) is { } prob) throw new ErroValidacao(prob);
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE usuarios SET senha_hash = @hash, atualizado_em = now() WHERE id = @id", new { id = u.Id, hash = Senha.GerarHash(p.Nova) }, tx);
        await Registro.GravarAsync(c, u, new("usuario.senha_trocada", "usuario", $"{u.Nome} trocou a própria senha.", u.Id.ToString()), tx);
        await tx.CommitAsync();
    }
}
