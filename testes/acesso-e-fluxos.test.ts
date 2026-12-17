/**
 * Testes com banco de dados real (banco de TESTE, recriado a cada execução).
 * Provam que um colaborador NÃO vê empresa, documento, obrigação nem atividade
 * de empresa fora da carteira dele — e testam os fluxos de documento e obrigação.
 */
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { sql } from "drizzle-orm";
import { prepararBancoDeTeste, temBancoDeTeste } from "./ajuda/banco";
import { usuarios } from "@/db/esquema";
import type { UsuarioLogado } from "@/modulos/acesso/regras";
import { gerarHashSenha } from "@/modulos/usuarios/senha";
import { definirAntivirus } from "@/modulos/documentos/antivirus";
import { ASSINATURA_EICAR, TesteEicarAntivirus } from "@/modulos/documentos/antivirus/teste-eicar";

const d = temBancoDeTeste ? describe : describe.skip;

d("Acesso por empresa e fluxos (banco de teste)", () => {
  let conexao: Awaited<ReturnType<typeof prepararBancoDeTeste>>;
  let admin: UsuarioLogado, ana: UsuarioLogado, bruno: UsuarioLogado;
  let empresaAna: string, empresaBruno: string;
  // módulos carregados depois de apontar o app para o banco de teste
  let E: typeof import("@/modulos/empresas/servico");
  let D: typeof import("@/modulos/documentos/servico");
  let O: typeof import("@/modulos/obrigacoes/servico");
  let A: typeof import("@/modulos/auditoria/consultas");
  let U: typeof import("@/modulos/usuarios/servico");

  beforeAll(async () => {
    conexao = await prepararBancoDeTeste();
    E = await import("@/modulos/empresas/servico");
    D = await import("@/modulos/documentos/servico");
    O = await import("@/modulos/obrigacoes/servico");
    A = await import("@/modulos/auditoria/consultas");
    U = await import("@/modulos/usuarios/servico");
    definirAntivirus(new TesteEicarAntivirus());

    const hash = await gerarHashSenha("senha-de-teste-123");
    const criar = async (nome: string, perfil: "admin" | "colaborador") => {
      const [x] = await conexao.db.insert(usuarios).values({ nome, email: `${nome.toLowerCase()}@teste.local`, perfil, senhaHash: hash }).returning();
      return { id: x.id, nome: x.nome, email: x.email, perfil: x.perfil } as UsuarioLogado;
    };
    admin = await criar("Admin", "admin");
    ana = await criar("Ana", "colaborador");
    bruno = await criar("Bruno", "colaborador");

    empresaAna = (await E.criarEmpresa(admin, { razaoSocial: "Padaria da Ana LTDA", cnpj: "11.222.333/0001-81", situacao: "ativa", regime: "simples_nacional", regimeInicio: "2020-01-01" })).id;
    empresaBruno = (await E.criarEmpresa(admin, { razaoSocial: "Oficina do Bruno LTDA", cnpj: "12.ABC.345/01DE-35", situacao: "ativa", regime: "lucro_presumido", regimeInicio: "2021-01-01" })).id;
    await E.atribuirEmpresas(admin, [empresaAna], ana.id, "carteira", "fiscal");
    await E.atribuirEmpresas(admin, [empresaBruno], bruno.id, "carteira", "geral");
  });

  afterAll(async () => {
    definirAntivirus(null);
    await conexao?.pool.end();
  });

  it("admin vê todas as empresas", async () => {
    expect((await E.listarEmpresas(admin)).map((e) => e.id).sort()).toEqual([empresaAna, empresaBruno].sort());
  });

  it("colaborador vê SÓ a empresa da carteira dele (lista, busca e detalhe)", async () => {
    expect((await E.listarEmpresas(ana)).map((e) => e.id)).toEqual([empresaAna]);
    expect((await E.listarEmpresas(ana, { busca: "Oficina" })).length).toBe(0);
    expect((await E.listarEmpresas(ana, { busca: "12ABC" })).length).toBe(0);
    expect(await E.obterEmpresa(ana, empresaBruno)).toBeNull();
    expect(await E.obterEmpresa(ana, empresaAna)).not.toBeNull();
    expect((await E.opcoesEmpresas(ana)).map((e) => e.id)).toEqual([empresaAna]);
    await expect(E.linhaDoTempoEmpresa(ana, empresaBruno)).rejects.toThrow(/acesso/);
  });

  it("colaborador não envia documento nem cadastra contato em empresa de outro", async () => {
    await expect(
      D.enviarDocumento(ana, { nome: "x.txt", conteudo: Buffer.from("oi") }, { empresaId: empresaBruno, tipo: "outro", canalOrigem: "email" }),
    ).rejects.toThrow(/acesso/);
    await expect(E.adicionarContato(ana, empresaBruno, { nome: "Fulano" })).rejects.toThrow(/acesso/);
  });

  it("colaborador não faz ações de admin", async () => {
    await expect(E.criarEmpresa(ana, { razaoSocial: "X", cnpj: "11444777000161", situacao: "ativa", regime: "mei", regimeInicio: "2026-01-01" })).rejects.toThrow(/administradores/);
    await expect(E.atribuirEmpresas(ana, [empresaBruno], ana.id, "carteira", "geral")).rejects.toThrow(/administradores/);
    await expect(O.gerarObrigacoes(ana, "2026-11")).rejects.toThrow(/administradores/);
    await expect(U.listarUsuarios(ana)).rejects.toThrow(/administradores/);
  });

  let docBruno: string;
  it("documento: arquivo limpo vai para o definitivo e só quem tem acesso baixa", async () => {
    const r = await D.enviarDocumento(bruno, { nome: "extrato.csv", conteudo: Buffer.from("data;valor\n01/11/2026;100,00\n") }, { empresaId: empresaBruno, tipo: "extrato_bancario", competencia: "2026-11", canalOrigem: "whatsapp", enviadoPor: "Sr. Bruno" });
    expect(r.verificacao).toBe("limpo");
    docBruno = r.documentoId;
    const doc = await D.obterDocumento(bruno, docBruno);
    expect(doc?.status).toBe("vinculado");
    expect(doc?.local).toBe("definitivo");

    expect(await D.obterDocumento(ana, docBruno)).toBeNull();
    expect(await D.arquivoParaDownload(ana, docBruno)).toBeNull();
    expect((await D.listarDocumentos(ana)).find((x) => x.id === docBruno)).toBeUndefined();
    await expect(D.mudarStatusDocumento(ana, docBruno, "aguardando_conferencia")).rejects.toThrow(/não encontrado/);
    expect((await D.arquivoParaDownload(bruno, docBruno))?.conteudo.toString()).toContain("100,00");
    expect((await D.arquivoParaDownload(admin, docBruno))).not.toBeNull();
  });

  it("documento: EICAR fica em quarentena, com problema, e não pode ser baixado", async () => {
    const r = await D.enviarDocumento(ana, { nome: "eicar.txt", conteudo: Buffer.from(ASSINATURA_EICAR) }, { empresaId: empresaAna, tipo: "outro", canalOrigem: "email" });
    expect(r.verificacao).toBe("infectado");
    const doc = await D.obterDocumento(ana, r.documentoId);
    expect(doc?.local).toBe("quarentena");
    expect(doc?.status).toBe("com_problema");
    await expect(D.arquivoParaDownload(ana, r.documentoId)).rejects.toThrow(/não foi liberado/);
    await expect(D.mudarStatusDocumento(ana, r.documentoId, "pendente_resolucao")).rejects.toThrow(/não foi liberado/);
  });

  it("documento: antivírus indisponível = continua em quarentena (pendente de resolução)", async () => {
    definirAntivirus(new TesteEicarAntivirus(true));
    const r = await D.enviarDocumento(ana, { nome: "nota.xml", conteudo: Buffer.from("<?xml version='1.0'?><nfe/>") }, { empresaId: empresaAna, tipo: "nota_fiscal", canalOrigem: "email" });
    definirAntivirus(new TesteEicarAntivirus());
    expect(r.verificacao).toBe("indisponivel");
    const doc = await D.obterDocumento(ana, r.documentoId);
    expect(doc?.local).toBe("quarentena");
    expect(doc?.status).toBe("pendente_resolucao");
    // Quando o antivírus volta, o admin manda verificar de novo e o arquivo é liberado.
    await D.verificarNovamente(admin, r.documentoId);
    const depois = await D.obterDocumento(ana, r.documentoId);
    expect(depois?.local).toBe("definitivo");
    expect(depois?.status).toBe("vinculado");
  });

  it("documento: extensão falsa é recusada e fica em quarentena", async () => {
    const exe = Buffer.concat([Buffer.from("MZ"), Buffer.alloc(100, 0)]);
    const r = await D.enviarDocumento(ana, { nome: "nota.pdf", conteudo: exe }, { empresaId: empresaAna, tipo: "nota_fiscal", canalOrigem: "email" });
    expect(r.verificacao).toBe("rejeitado");
    expect((await D.obterDocumento(ana, r.documentoId))?.local).toBe("quarentena");
  });

  it("documento: duplicata é avisada (sem revelar detalhes a quem não tem acesso)", async () => {
    const conteudo = Buffer.from("data;valor\n01/11/2026;100,00\n"); // igual ao extrato do Bruno
    const r = await D.enviarDocumento(ana, { nome: "copia.csv", conteudo }, { empresaId: empresaAna, tipo: "extrato_bancario", canalOrigem: "email" });
    expect(r.duplicado?.id).toBeNull();
    expect(r.duplicado?.descricao).toMatch(/não acessa/);
    const r2 = await D.enviarDocumento(bruno, { nome: "de-novo.csv", conteudo }, { empresaId: empresaBruno, tipo: "extrato_bancario", canalOrigem: "email" });
    expect(r2.duplicado?.id).toBe(docBruno);
  });

  it("triagem: documento sem empresa só aparece para quem enviou e para o admin; colaborador só vincula à própria carteira", async () => {
    const r = await D.enviarDocumento(ana, { nome: "sem-dono.txt", conteudo: Buffer.from("documento sem empresa") }, { tipo: "outro", canalOrigem: "pessoalmente" });
    expect((await D.obterDocumento(ana, r.documentoId))?.status).toBe("aguardando_identificacao");
    expect(await D.obterDocumento(bruno, r.documentoId)).toBeNull();
    expect((await D.listarDocumentos(admin, { semEmpresa: true })).map((x) => x.id)).toContain(r.documentoId);
    await expect(D.triarDocumento(ana, r.documentoId, { empresaId: empresaBruno })).rejects.toThrow(/acesso/);
    await D.triarDocumento(ana, r.documentoId, { empresaId: empresaAna, competencia: "2026-11" });
    const doc = await D.obterDocumento(ana, r.documentoId);
    expect(doc?.empresaId).toBe(empresaAna);
    expect(doc?.status).toBe("vinculado");
    const tl = await D.linhaDoTempoDocumento(ana, r.documentoId);
    expect(tl.map((t) => t.acao)).toEqual(expect.arrayContaining(["documento.recebido", "documento.verificacao", "documento.triado"]));
  });

  it("obrigações: geração respeita o regime NA competência e a validade da regra; colaborador só vê as dele", async () => {
    await O.salvarRegra(admin, null, { nome: "DAS", tipo: "fiscal", regimes: ["simples_nacional"], diaVencimento: 20, mesesAposCompetencia: 1, ajusteDiaUtil: "postergar", vigenciaInicio: "2020-01", vigenciaFim: "", ativa: true, descricao: "" });
    await O.salvarRegra(admin, null, { nome: "Regra antiga", tipo: "fiscal", regimes: ["simples_nacional"], diaVencimento: 10, mesesAposCompetencia: 1, ajusteDiaUtil: "manter", vigenciaInicio: "2020-01", vigenciaFim: "2025-12", ativa: true, descricao: "" });
    await O.salvarRegra(admin, null, { nome: "DCTFWeb", tipo: "fiscal", regimes: ["lucro_presumido", "lucro_real"], diaVencimento: 15, mesesAposCompetencia: 1, ajusteDiaUtil: "antecipar", vigenciaInicio: "2020-01", vigenciaFim: "", ativa: true, descricao: "" });
    // A empresa da Ana passa para Lucro Presumido em 01/12/2026.
    await E.mudarRegime(admin, empresaAna, "lucro_presumido", "2026-12-01");

    const nov = await O.gerarObrigacoes(admin, "2026-11");
    expect(nov.criadas).toBe(2); // Ana: DAS (Simples em nov); Bruno: DCTFWeb
    expect((await O.gerarObrigacoes(admin, "2026-11")).criadas).toBe(0); // não duplica
    const dez = await O.gerarObrigacoes(admin, "2026-12");
    expect(dez.criadas).toBe(2); // Ana já em Presumido: DCTFWeb; Bruno: DCTFWeb

    const daAna = await O.listarObrigacoes(ana, { situacao: "todas" });
    expect(daAna.every((o) => o.empresaId === empresaAna)).toBe(true);
    expect(daAna.map((o) => `${o.nome}/${o.competencia}`).sort()).toEqual(["DAS/2026-11", "DCTFWeb/2026-12"]);
    expect(daAna.find((o) => o.nome === "DAS")?.responsavel).toBe("Ana");

    const doBruno = await O.listarObrigacoes(bruno, { situacao: "todas" });
    await expect(O.concluirObrigacao(ana, doBruno[0].id)).rejects.toThrow(/não encontrada/);
    await O.concluirObrigacao(ana, daAna[0].id);
    const concl = await O.listarObrigacoes(ana, { situacao: "concluidas" });
    expect(concl[0].concluidaPor).toBe("Ana");
  });

  it("atividades: colaborador não vê o registro de empresa de outro", async () => {
    const daAna = await A.atividadesRecentes(ana, 500);
    expect(daAna.length).toBeGreaterThan(0);
    expect(daAna.every((a) => a.empresaId === empresaAna || a.empresaId === null)).toBe(true);
    expect(daAna.some((a) => a.empresaId === empresaBruno)).toBe(false);
  });

  it("auditoria é só inserção: o banco recusa alterar ou apagar", async () => {
    await expect(conexao.db.execute(sql`UPDATE atividades SET descricao = 'x'`)).rejects.toThrow();
    await expect(conexao.db.execute(sql`DELETE FROM atividades`)).rejects.toThrow();
  });

  it("perder a carteira tira o acesso na hora", async () => {
    const emp = await E.obterEmpresa(admin, empresaAna);
    await E.removerAcesso(admin, emp!.acessos.find((a) => a.usuarioId === ana.id)!.id);
    expect(await E.listarEmpresas(ana)).toEqual([]);
    expect(await O.listarObrigacoes(ana, { situacao: "todas" })).toEqual([]);
  });
});
