/**
 * Cria o administrador inicial (dados do .env) e DADOS FICTÍCIOS para testar.
 * Pode rodar de novo: o que já existe não é duplicado.
 * Nenhum dado real de cliente é criado aqui.
 */
import { eq } from "drizzle-orm";
import { conectar, definirBanco } from "../src/db";
import { empresas, obrigacaoRegras, usuarios } from "../src/db/esquema";
import type { UsuarioLogado } from "../src/modulos/acesso/regras";
import { calcularDigitosCnpj } from "../src/modulos/empresas/cnpj";
import { gerarHashSenha, problemaNaSenha } from "../src/modulos/usuarios/senha";

function exigir(nome: string): string {
  const v = process.env[nome];
  if (!v) {
    console.error(`✖ Preencha ${nome} no arquivo .env`);
    process.exit(1);
  }
  return v;
}

/** CNPJ fictício válido a partir de 8 dígitos de raiz. */
function cnpjFicticio(raiz8: string, ordem = "0001") {
  const base = raiz8 + ordem;
  return base + calcularDigitosCnpj(base);
}

async function main() {
  const conexao = conectar(exigir("DATABASE_URL"));
  definirBanco(conexao);
  const db = conexao.db;
  const E = await import("../src/modulos/empresas/servico");
  const O = await import("../src/modulos/obrigacoes/servico");

  // ---------------- administrador
  const adminEmail = exigir("ADMIN_EMAIL").trim().toLowerCase();
  const adminSenha = exigir("ADMIN_SENHA");
  const problema = problemaNaSenha(adminSenha);
  if (problema) {
    console.error(`✖ ADMIN_SENHA: ${problema}`);
    process.exit(1);
  }
  let [admin] = await db.select().from(usuarios).where(eq(usuarios.email, adminEmail));
  if (!admin) {
    [admin] = await db
      .insert(usuarios)
      .values({ nome: process.env.ADMIN_NOME || "Administrador", email: adminEmail, perfil: "admin", senhaHash: await gerarHashSenha(adminSenha) })
      .returning();
    console.log(`✔ Administrador criado: ${adminEmail}`);
  } else console.log(`- Administrador ${adminEmail} já existe (senha não alterada).`);
  const eu: UsuarioLogado = { id: admin.id, nome: admin.nome, email: admin.email, perfil: "admin" };

  // ---------------- colaboradores fictícios
  const senhaColab = process.env.SEED_SENHA_COLABORADORES;
  const colaboradores: Record<string, string> = {};
  if (senhaColab && !problemaNaSenha(senhaColab)) {
    const hash = await gerarHashSenha(senhaColab);
    for (const [nome, email] of [
      ["Carla Fictícia", "carla@escritorio.exemplo"],
      ["Diego Fictício", "diego@escritorio.exemplo"],
    ]) {
      let [c] = await db.select().from(usuarios).where(eq(usuarios.email, email));
      if (!c) [c] = await db.insert(usuarios).values({ nome, email, perfil: "colaborador", senhaHash: hash }).returning();
      colaboradores[nome] = c.id;
    }
    console.log("✔ Colaboradores fictícios: carla@escritorio.exemplo e diego@escritorio.exemplo (senha = SEED_SENHA_COLABORADORES)");
  } else console.log("- SEED_SENHA_COLABORADORES vazia ou curta: colaboradores fictícios não criados.");

  // ---------------- empresas fictícias
  const ficticias = [
    { razaoSocial: "Padaria Pão Dourado LTDA (FICTÍCIA)", nomeFantasia: "Pão Dourado", raiz: "10000001", regime: "simples_nacional", dominio: "101", resp: "Carla Fictícia", area: "fiscal" },
    { razaoSocial: "Oficina Roda Viva ME (FICTÍCIA)", nomeFantasia: "Roda Viva", raiz: "10000002", regime: "simples_nacional", dominio: "102", resp: "Carla Fictícia", area: "geral" },
    { razaoSocial: "Maria Bordados MEI (FICTÍCIA)", nomeFantasia: null, raiz: "10000003", regime: "mei", dominio: "103", resp: "Diego Fictício", area: "geral" },
    { razaoSocial: "Construtora Alicerce S.A. (FICTÍCIA)", nomeFantasia: "Alicerce", raiz: "10000004", regime: "lucro_real", dominio: "104", resp: "Diego Fictício", area: "contabil" },
    { razaoSocial: "Clínica Bem Estar LTDA (FICTÍCIA)", nomeFantasia: "Bem Estar", raiz: "10000005", regime: "lucro_presumido", dominio: "105", resp: null, area: "geral" },
    { razaoSocial: "Mercado Bom Preço LTDA (FICTÍCIA)", nomeFantasia: "Bom Preço", raiz: "10000006", regime: "simples_hibrido", dominio: "106", resp: "Carla Fictícia", area: "fiscal" },
  ] as const;
  let criadas = 0;
  for (const f of ficticias) {
    const cnpj = cnpjFicticio(f.raiz);
    const [existe] = await db.select({ id: empresas.id }).from(empresas).where(eq(empresas.cnpj, cnpj));
    if (existe) continue;
    const e = await E.criarEmpresa(eu, {
      razaoSocial: f.razaoSocial,
      nomeFantasia: f.nomeFantasia ?? "",
      cnpj,
      codigoDominio: f.dominio,
      situacao: "ativa",
      observacoes: "Empresa fictícia criada pelo seed para testes.",
      regime: f.regime,
      regimeInicio: "2024-01-01",
    });
    await E.adicionarContato(eu, e.id, { nome: "Contato Fictício", telefone: "(65) 90000-0000", email: "contato@cliente.exemplo", podeEnviar: "Notas, extratos e folha" });
    if (f.resp && colaboradores[f.resp]) await E.atribuirEmpresas(eu, [e.id], colaboradores[f.resp], "carteira", f.area);
    criadas++;
  }
  console.log(`✔ Empresas fictícias criadas: ${criadas}`);

  // ---------------- catálogo de exemplo
  const [temRegra] = await db.select({ id: obrigacaoRegras.id }).from(obrigacaoRegras).limit(1);
  if (!temRegra) {
    const aviso = "EXEMPLO criado pelo seed — confira o prazo na legislação antes de usar.";
    const regras: Parameters<typeof O.salvarRegra>[2][] = [
      { nome: "DAS — Simples Nacional", tipo: "fiscal", regimes: ["simples_nacional", "simples_hibrido"], diaVencimento: 20, mesesAposCompetencia: 1, ajusteDiaUtil: "postergar", vigenciaInicio: "2024-01", vigenciaFim: "", ativa: true, descricao: aviso },
      { nome: "DAS-MEI", tipo: "fiscal", regimes: ["mei"], diaVencimento: 20, mesesAposCompetencia: 1, ajusteDiaUtil: "postergar", vigenciaInicio: "2024-01", vigenciaFim: "", ativa: true, descricao: aviso },
      { nome: "DCTFWeb", tipo: "fiscal", regimes: ["simples_nacional", "simples_hibrido", "lucro_presumido", "lucro_real"], diaVencimento: 15, mesesAposCompetencia: 1, ajusteDiaUtil: "antecipar", vigenciaInicio: "2024-01", vigenciaFim: "", ativa: true, descricao: aviso },
      { nome: "Folha de pagamento", tipo: "trabalhista", regimes: ["simples_nacional", "simples_hibrido", "lucro_presumido", "lucro_real"], diaVencimento: 5, mesesAposCompetencia: 1, ajusteDiaUtil: "antecipar", vigenciaInicio: "2024-01", vigenciaFim: "", ativa: true, descricao: aviso },
      { nome: "Conciliação contábil mensal", tipo: "contabil", regimes: ["lucro_presumido", "lucro_real"], diaVencimento: 25, mesesAposCompetencia: 1, ajusteDiaUtil: "antecipar", vigenciaInicio: "2024-01", vigenciaFim: "", ativa: true, descricao: "Rotina interna de exemplo." },
    ];
    for (const r of regras) await O.salvarRegra(eu, null, r);
    console.log(`✔ ${regras.length} regras de EXEMPLO no catálogo de obrigações (revise os prazos!).`);
  } else console.log("- Catálogo de obrigações já tem regras.");

  await conexao.pool.end();
  console.log("Pronto.");
}

main().catch((e) => {
  console.error("✖ Erro no seed:", e.message);
  process.exit(1);
});
