using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Servicos;

namespace CentralContabil.Servidor.Infra;

/// <summary>
/// Cria o administrador inicial (dados do .env) e DADOS FICTÍCIOS para testar.
/// Pode rodar de novo: o que já existe não é duplicado. Nenhum dado real de cliente é criado.
/// </summary>
public static class Seed
{
    public static async Task ExecutarAsync(Ambiente amb, Bd bd, EmpresasServico empresas, ObrigacoesServico obrig, Action<string> log)
    {
        string Exigir(string chave) => amb.Valores.TryGetValue(chave, out var v) && v != ""
            ? v : throw new InvalidOperationException($"Preencha {chave} no arquivo .env");

        var email = Exigir("ADMIN_EMAIL").Trim().ToLowerInvariant();
        var senha = Exigir("ADMIN_SENHA");
        if (Senha.Problema(senha) is { } prob) throw new InvalidOperationException($"ADMIN_SENHA: {prob}");
        // Nome de pessoa (fictício) para o rodapé do aplicativo mostrar nome e perfil diferentes.
        var nomeAdmin = amb.Valores.TryGetValue("ADMIN_NOME", out var n) && n != "" && n != "Administrador" ? n : "Tony";

        await using var c = await bd.AbrirAsync();
        var adminId = await c.EscalarAsync<Guid?>("SELECT id FROM usuarios WHERE email = @email", new { email });
        if (adminId is null)
        {
            adminId = await c.EscalarAsync<Guid>("INSERT INTO usuarios (nome, email, perfil, senha_hash) VALUES (@n, @e, 'admin', @h) RETURNING id",
                new { n = nomeAdmin, e = email, h = Senha.GerarHash(senha) });
            log($"✔ Administrador criado: {email}");
        }
        else
        {
            // Admin criado antes com um nome genérico: passa a usar o nome do .env (ou "Tony").
            if (await c.ExecutarAsync("UPDATE usuarios SET nome = @n, atualizado_em = now() WHERE id = @id AND nome IN ('Administrador', 'Ana Souza') AND nome <> @n",
                    new { n = nomeAdmin, id = adminId.Value }) > 0)
            {
                await Registro.GravarAsync(c, null, new("usuario.alterado", "usuario", $"Nome do administrador alterado para {nomeAdmin} (seed).",
                    adminId.Value.ToString(), Antes: new Dictionary<string, object?> { ["nome"] = "nome anterior (genérico)" },
                    Depois: new Dictionary<string, object?> { ["nome"] = nomeAdmin }));
                log($"✔ Nome do administrador atualizado para {nomeAdmin}.");
            }
            log($"- Administrador {email} já existe (senha não alterada).");
        }
        var eu = new UsuarioLogado(adminId.Value, nomeAdmin, email, "admin");

        // ---------------- colaboradores fictícios
        var colaboradores = new Dictionary<string, Guid>();
        if (amb.Valores.TryGetValue("SEED_SENHA_COLABORADORES", out var sc) && Senha.Problema(sc) is null)
        {
            foreach (var (nome, em) in new[] { ("Carla Fictícia", "carla@escritorio.exemplo"), ("Diego Fictício", "diego@escritorio.exemplo") })
            {
                var id = await c.EscalarAsync<Guid?>("SELECT id FROM usuarios WHERE email = @em", new { em })
                         ?? await c.EscalarAsync<Guid>("INSERT INTO usuarios (nome, email, perfil, senha_hash) VALUES (@nome, @em, 'colaborador', @h) RETURNING id",
                             new { nome, em, h = Senha.GerarHash(sc) });
                colaboradores[nome] = id;
            }
            log("✔ Colaboradores fictícios: carla@escritorio.exemplo e diego@escritorio.exemplo (senha = SEED_SENHA_COLABORADORES)");
        }
        else log("- SEED_SENHA_COLABORADORES vazia ou curta: colaboradores fictícios não criados.");

        // ---------------- empresas fictícias (CNPJs válidos, inventados)
        var ficticias = new (string Razao, string? Fantasia, string Raiz, string Regime, string Dominio, string? Resp, string Area)[]
        {
            ("Padaria Pão Dourado LTDA (FICTÍCIA)", "Pão Dourado", "10000001", "simples_nacional", "101", "Carla Fictícia", "fiscal"),
            ("Oficina Roda Viva ME (FICTÍCIA)", "Roda Viva", "10000002", "simples_nacional", "102", "Carla Fictícia", "geral"),
            ("Maria Bordados MEI (FICTÍCIA)", null, "10000003", "mei", "103", "Diego Fictício", "geral"),
            ("Construtora Alicerce S.A. (FICTÍCIA)", "Alicerce", "10000004", "lucro_real", "104", "Diego Fictício", "contabil"),
            ("Clínica Bem Estar LTDA (FICTÍCIA)", "Bem Estar", "10000005", "lucro_presumido", "105", null, "geral"),
            ("Mercado Bom Preço LTDA (FICTÍCIA)", "Bom Preço", "10000006", "simples_hibrido", "106", "Carla Fictícia", "fiscal"),
        };
        var criadas = 0;
        foreach (var f in ficticias)
        {
            var base12 = f.Raiz + "0001";
            var cnpj = base12 + Cnpj.CalcularDigitos(base12);
            if (await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM empresas WHERE cnpj = @cnpj)", new { cnpj })) continue;
            var id = await empresas.CriarAsync(eu, new PedidoNovaEmpresa(
                new EmpresaDados(f.Razao, f.Fantasia, cnpj, f.Dominio, "ativa", "Empresa fictícia criada pelo seed para testes."), f.Regime, "2024-01-01"));
            await empresas.AdicionarContatoAsync(eu, id, new PedidoNovoContato("Contato Fictício", "(65) 90000-0000", "contato@cliente.exemplo", "Notas, extratos e folha"));
            if (f.Resp is not null && colaboradores.TryGetValue(f.Resp, out var uid))
                await empresas.AtribuirAsync(eu, new PedidoAtribuir([id], uid, "carteira", f.Area));
            criadas++;
        }
        log($"✔ Empresas fictícias criadas: {criadas}");

        // ---------------- catálogo de EXEMPLO
        if (!await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM obrigacao_regras)"))
        {
            const string aviso = "EXEMPLO criado pelo seed — confira o prazo na legislação antes de usar.";
            List<string> todos = ["simples_nacional", "simples_hibrido", "lucro_presumido", "lucro_real"];
            var regras = new DadosRegra[]
            {
                new("DAS — Simples Nacional", "fiscal", ["simples_nacional", "simples_hibrido"], 20, 1, "postergar", "2024-01", null, true, aviso),
                new("DAS-MEI", "fiscal", ["mei"], 20, 1, "postergar", "2024-01", null, true, aviso),
                new("DCTFWeb", "fiscal", todos, 15, 1, "antecipar", "2024-01", null, true, aviso),
                new("Folha de pagamento", "trabalhista", todos, 5, 1, "antecipar", "2024-01", null, true, aviso),
                new("Conciliação contábil mensal", "contabil", ["lucro_presumido", "lucro_real"], 25, 1, "antecipar", "2024-01", null, true, "Rotina interna de exemplo."),
            };
            foreach (var r in regras) await obrig.SalvarRegraAsync(eu, null, r);
            log($"✔ {regras.Length} regras de EXEMPLO no catálogo de obrigações (revise os prazos!).");
        }
        else log("- Catálogo de obrigações já tem regras.");
    }
}
