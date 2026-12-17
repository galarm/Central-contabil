import { and, asc, desc, eq, ilike, inArray, or, sql } from "drizzle-orm";
import { z } from "zod";
import { banco } from "@/db";
import { ref } from "@/db/ref";
import { atividades, empresaAcessos, empresaContatos, empresaRegimes, empresas, usuarios } from "@/db/esquema";
import { hojeISO, somarDias } from "@/lib/datas";
import { ErroValidacao } from "@/lib/erros";
import {
  exigirAcessoEmpresa,
  exigirPerfilAdmin,
  filtroEmpresa,
  podeAcessarEmpresa,
  type UsuarioLogado,
} from "@/modulos/acesso/regras";
import { diferenca, registrarAtividade } from "@/modulos/auditoria/registrar";
import { cnpjValido, formatarCnpj, limparCnpj } from "./cnpj";
import { REGIMES, validarNovoPeriodo, type Regime } from "./regimes";

const regimeZ = z.enum(Object.keys(REGIMES) as [Regime, ...Regime[]]);
const dataZ = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, "Data inválida.");
const textoOpcional = z
  .string()
  .trim()
  .transform((v) => (v === "" ? null : v))
  .nullable()
  .optional();

export const SITUACOES = { ativa: "Ativa", paralisada: "Paralisada", baixada: "Baixada" } as const;
export const AREAS = { geral: "Geral", fiscal: "Fiscal", contabil: "Contábil", pessoal: "Pessoal (DP)" } as const;

/** Subconsulta: regime em vigor hoje. */
function regimeAtualSql(hoje: string) {
  return sql<Regime | null>`(SELECT r.regime FROM ${empresaRegimes} r WHERE r.empresa_id = ${ref(empresas.id)}
    AND r.inicio <= ${hoje} AND (r.fim IS NULL OR r.fim >= ${hoje}) ORDER BY r.inicio DESC LIMIT 1)`;
}

// ------------------------------------------------------------------ consultas
export type FiltrosEmpresa = {
  busca?: string;
  regime?: string;
  situacao?: string;
  responsavelId?: string; // "sem" = sem responsável
};

export async function listarEmpresas(u: UsuarioLogado, f: FiltrosEmpresa = {}) {
  const hoje = hojeISO();
  const condicoes = [filtroEmpresa(u, empresas.id)];
  if (f.busca?.trim()) {
    const termo = `%${f.busca.trim()}%`;
    const digitos = limparCnpj(f.busca);
    condicoes.push(
      or(
        ilike(empresas.razaoSocial, termo),
        ilike(empresas.nomeFantasia, termo),
        ilike(empresas.codigoDominio, termo),
        digitos.length >= 3 ? ilike(empresas.cnpj, `%${digitos}%`) : undefined,
      )!,
    );
  }
  if (f.situacao && f.situacao in SITUACOES) condicoes.push(eq(empresas.situacao, f.situacao as keyof typeof SITUACOES));
  if (f.regime && f.regime in REGIMES) condicoes.push(sql`${regimeAtualSql(hoje)} = ${f.regime}`);
  if (f.responsavelId === "sem")
    condicoes.push(sql`NOT EXISTS (SELECT 1 FROM ${empresaAcessos} a WHERE a.empresa_id = ${ref(empresas.id)} AND a.tipo = 'carteira')`);
  else if (f.responsavelId && z.uuid().safeParse(f.responsavelId).success)
    condicoes.push(
      sql`EXISTS (SELECT 1 FROM ${empresaAcessos} a WHERE a.empresa_id = ${ref(empresas.id)} AND a.tipo = 'carteira' AND a.usuario_id = ${f.responsavelId})`,
    );

  return banco()
    .select({
      id: empresas.id,
      razaoSocial: empresas.razaoSocial,
      nomeFantasia: empresas.nomeFantasia,
      cnpj: empresas.cnpj,
      codigoDominio: empresas.codigoDominio,
      situacao: empresas.situacao,
      regimeAtual: regimeAtualSql(hoje),
      responsaveis: sql<string | null>`(SELECT string_agg(us.nome, ', ' ORDER BY us.nome) FROM ${empresaAcessos} a
        JOIN ${usuarios} us ON us.id = a.usuario_id WHERE a.empresa_id = ${ref(empresas.id)} AND a.tipo = 'carteira')`,
    })
    .from(empresas)
    .where(and(...condicoes))
    .orderBy(asc(empresas.razaoSocial));
}

/** Lista curta para caixas de seleção (só empresas que o usuário pode ver). */
export async function opcoesEmpresas(u: UsuarioLogado) {
  return banco()
    .select({ id: empresas.id, razaoSocial: empresas.razaoSocial, cnpj: empresas.cnpj })
    .from(empresas)
    .where(and(filtroEmpresa(u, empresas.id), sql`${empresas.situacao} <> 'baixada'`))
    .orderBy(asc(empresas.razaoSocial));
}

/** Empresa completa. Devolve null se não existir OU se o usuário não tiver acesso. */
export async function obterEmpresa(u: UsuarioLogado, id: string) {
  if (!z.uuid().safeParse(id).success) return null;
  if (!(await podeAcessarEmpresa(u, id))) return null;
  const db = banco();
  const [empresa] = await db.select().from(empresas).where(eq(empresas.id, id));
  if (!empresa) return null;
  const [regimes, contatos, acessos] = await Promise.all([
    db.select().from(empresaRegimes).where(eq(empresaRegimes.empresaId, id)).orderBy(desc(empresaRegimes.inicio)),
    db.select().from(empresaContatos).where(eq(empresaContatos.empresaId, id)).orderBy(desc(empresaContatos.ativo), asc(empresaContatos.nome)),
    db
      .select({ id: empresaAcessos.id, usuarioId: empresaAcessos.usuarioId, nome: usuarios.nome, tipo: empresaAcessos.tipo, area: empresaAcessos.area })
      .from(empresaAcessos)
      .innerJoin(usuarios, eq(usuarios.id, empresaAcessos.usuarioId))
      .where(eq(empresaAcessos.empresaId, id))
      .orderBy(asc(empresaAcessos.tipo), asc(usuarios.nome)),
  ]);
  const hoje = hojeISO();
  const regimeAtual = regimes.find((r) => r.inicio <= hoje && (r.fim === null || r.fim >= hoje))?.regime ?? null;
  return { ...empresa, regimeAtual, regimes, contatos, acessos };
}

export async function linhaDoTempoEmpresa(u: UsuarioLogado, empresaId: string, limite = 100) {
  await exigirAcessoEmpresa(u, empresaId);
  return banco()
    .select()
    .from(atividades)
    .where(eq(atividades.empresaId, empresaId))
    .orderBy(desc(atividades.criadoEm), desc(atividades.id))
    .limit(limite);
}

// ------------------------------------------------------------------ cadastro
const esquemaEmpresa = z.object({
  razaoSocial: z.string().trim().min(2, "Informe a razão social."),
  nomeFantasia: textoOpcional,
  cnpj: z
    .string()
    .transform(limparCnpj)
    .refine(cnpjValido, "CNPJ inválido (confira os dígitos)."),
  codigoDominio: textoOpcional,
  situacao: z.enum(["ativa", "paralisada", "baixada"]),
  observacoes: textoOpcional,
});

const esquemaNovaEmpresa = esquemaEmpresa.extend({
  regime: regimeZ,
  regimeInicio: dataZ,
});

export async function criarEmpresa(u: UsuarioLogado, dados: z.input<typeof esquemaNovaEmpresa>) {
  exigirPerfilAdmin(u);
  const d = esquemaNovaEmpresa.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  const { regime, regimeInicio, ...empresa } = d.data;
  const [existe] = await banco().select({ id: empresas.id }).from(empresas).where(eq(empresas.cnpj, empresa.cnpj));
  if (existe) throw new ErroValidacao(`Já existe uma empresa com o CNPJ ${formatarCnpj(empresa.cnpj)}.`);

  return banco().transaction(async (tx) => {
    const [nova] = await tx.insert(empresas).values(empresa).returning();
    await tx.insert(empresaRegimes).values({ empresaId: nova.id, regime, inicio: regimeInicio });
    await registrarAtividade(
      u,
      {
        acao: "empresa.criada",
        entidade: "empresa",
        entidadeId: nova.id,
        empresaId: nova.id,
        descricao: `Empresa ${nova.razaoSocial} cadastrada (${REGIMES[regime]} desde ${regimeInicio}).`,
        depois: { ...nova, regime, regimeInicio },
      },
      tx,
    );
    return nova;
  });
}

export async function atualizarEmpresa(u: UsuarioLogado, id: string, dados: z.input<typeof esquemaEmpresa>) {
  exigirPerfilAdmin(u);
  const d = esquemaEmpresa.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  const [outra] = await banco()
    .select({ id: empresas.id })
    .from(empresas)
    .where(and(eq(empresas.cnpj, d.data.cnpj), sql`${ref(empresas.id)} <> ${id}`));
  if (outra) throw new ErroValidacao("Já existe outra empresa com este CNPJ.");

  return banco().transaction(async (tx) => {
    const [antes] = await tx.select().from(empresas).where(eq(empresas.id, id));
    if (!antes) throw new ErroValidacao("Empresa não encontrada.");
    const [depois] = await tx.update(empresas).set({ ...d.data, atualizadoEm: new Date() }).where(eq(empresas.id, id)).returning();
    const dif = diferenca(antes, depois);
    if (dif.mudou) {
      const mudouSituacao = antes.situacao !== depois.situacao;
      await registrarAtividade(
        u,
        {
          acao: mudouSituacao ? "empresa.situacao" : "empresa.alterada",
          entidade: "empresa",
          entidadeId: id,
          empresaId: id,
          descricao: mudouSituacao
            ? `Situação alterada de ${SITUACOES[antes.situacao]} para ${SITUACOES[depois.situacao]}.`
            : `Dados cadastrais alterados (${Object.keys(dif.depois).join(", ")}).`,
          antes: dif.antes,
          depois: dif.depois,
        },
        tx,
      );
    }
    return depois;
  });
}

/**
 * Muda o regime a partir de uma data: encerra o período em aberto no dia anterior
 * e abre o novo. Sem sobreposições.
 */
export async function mudarRegime(u: UsuarioLogado, empresaId: string, regimeBruto: string, inicioBruto: string) {
  exigirPerfilAdmin(u);
  const regime = regimeZ.safeParse(regimeBruto);
  const inicio = dataZ.safeParse(inicioBruto);
  if (!regime.success || !inicio.success) throw new ErroValidacao("Informe o regime e a data de início.");

  return banco().transaction(async (tx) => {
    const historico = await tx.select().from(empresaRegimes).where(eq(empresaRegimes.empresaId, empresaId));
    const aberto = historico.find((h) => h.fim === null);
    if (aberto && aberto.regime === regime.data) throw new ErroValidacao("A empresa já está neste regime.");
    if (aberto && aberto.inicio >= inicio.data)
      throw new ErroValidacao(`O novo regime precisa começar depois de ${aberto.inicio} (início do regime atual).`);

    const fimAnterior = somarDias(inicio.data, -1);
    const simulado = historico.map((h) => (aberto && h.id === aberto.id ? { ...h, fim: fimAnterior } : h));
    const erro = validarNovoPeriodo(simulado, { regime: regime.data, inicio: inicio.data, fim: null });
    if (erro) throw new ErroValidacao(erro);

    if (aberto) await tx.update(empresaRegimes).set({ fim: fimAnterior }).where(eq(empresaRegimes.id, aberto.id));
    await tx.insert(empresaRegimes).values({ empresaId, regime: regime.data, inicio: inicio.data });
    await registrarAtividade(
      u,
      {
        acao: "empresa.regime",
        entidade: "empresa",
        entidadeId: empresaId,
        empresaId,
        descricao: `Regime alterado${aberto ? ` de ${REGIMES[aberto.regime]}` : ""} para ${REGIMES[regime.data]} a partir de ${inicio.data}.`,
        antes: aberto ? { regime: aberto.regime, inicio: aberto.inicio, fim: null } : null,
        depois: { regime: regime.data, inicio: inicio.data, fimDoAnterior: aberto ? fimAnterior : null },
      },
      tx,
    );
  });
}

// ------------------------------------------------------------------ contatos autorizados
const esquemaContato = z.object({
  nome: z.string().trim().min(2, "Informe o nome do contato."),
  telefone: textoOpcional,
  email: z
    .string()
    .trim()
    .transform((v) => (v === "" ? null : v))
    .nullable()
    .optional()
    .refine((v) => !v || z.email().safeParse(v).success, "E-mail do contato inválido."),
  podeEnviar: textoOpcional,
});

/** Contatos podem ser mantidos por quem tem acesso à empresa. */
export async function adicionarContato(u: UsuarioLogado, empresaId: string, dados: z.input<typeof esquemaContato>) {
  await exigirAcessoEmpresa(u, empresaId);
  const d = esquemaContato.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  await banco().transaction(async (tx) => {
    const [c] = await tx.insert(empresaContatos).values({ ...d.data, empresaId }).returning();
    await registrarAtividade(u, { acao: "contato.criado", entidade: "empresa", entidadeId: empresaId, empresaId, descricao: `Contato autorizado ${c.nome} adicionado.`, depois: c }, tx);
  });
}

export async function alternarContato(u: UsuarioLogado, contatoId: string) {
  const [c] = await banco().select().from(empresaContatos).where(eq(empresaContatos.id, contatoId));
  if (!c) throw new ErroValidacao("Contato não encontrado.");
  await exigirAcessoEmpresa(u, c.empresaId);
  await banco().transaction(async (tx) => {
    await tx.update(empresaContatos).set({ ativo: !c.ativo }).where(eq(empresaContatos.id, contatoId));
    await registrarAtividade(
      u,
      {
        acao: "contato.alterado",
        entidade: "empresa",
        entidadeId: c.empresaId,
        empresaId: c.empresaId,
        descricao: `Contato ${c.nome} ${c.ativo ? "desativado" : "reativado"}.`,
        antes: { ativo: c.ativo },
        depois: { ativo: !c.ativo },
      },
      tx,
    );
  });
}

// ------------------------------------------------------------------ carteira e acessos
const tipoAcessoZ = z.enum(["carteira", "liberado"]);
const areaZ = z.enum(["geral", "fiscal", "contabil", "pessoal"]);

/** Atribui (ou atualiza) o acesso de um funcionário a várias empresas. Só admin. */
export async function atribuirEmpresas(
  u: UsuarioLogado,
  empresaIds: string[],
  usuarioId: string,
  tipoBruto: string,
  areaBruta: string,
) {
  exigirPerfilAdmin(u);
  const tipo = tipoAcessoZ.parse(tipoBruto);
  const area = areaZ.parse(areaBruta);
  if (empresaIds.length === 0) throw new ErroValidacao("Selecione pelo menos uma empresa.");
  const [alvo] = await banco().select().from(usuarios).where(eq(usuarios.id, usuarioId));
  if (!alvo || !alvo.ativo) throw new ErroValidacao("Funcionário não encontrado ou inativo.");

  await banco().transaction(async (tx) => {
    const existentes = await tx
      .select()
      .from(empresaAcessos)
      .where(and(eq(empresaAcessos.usuarioId, usuarioId), inArray(empresaAcessos.empresaId, empresaIds)));
    const listaEmpresas = await tx.select({ id: empresas.id, nome: empresas.razaoSocial }).from(empresas).where(inArray(empresas.id, empresaIds));
    for (const e of listaEmpresas) {
      const atual = existentes.find((x) => x.empresaId === e.id);
      if (atual && atual.tipo === tipo && atual.area === area) continue;
      if (atual) await tx.update(empresaAcessos).set({ tipo, area }).where(eq(empresaAcessos.id, atual.id));
      else await tx.insert(empresaAcessos).values({ empresaId: e.id, usuarioId, tipo, area });
      await registrarAtividade(
        u,
        {
          acao: "carteira.atribuida",
          entidade: "empresa",
          entidadeId: e.id,
          empresaId: e.id,
          descricao:
            tipo === "carteira"
              ? `${alvo.nome} incluído(a) na carteira como responsável (${AREAS[area]}).`
              : `Acesso liberado para ${alvo.nome} (${AREAS[area]}).`,
          antes: atual ? { usuario: alvo.nome, tipo: atual.tipo, area: atual.area } : null,
          depois: { usuario: alvo.nome, tipo, area },
        },
        tx,
      );
    }
  });
}

export async function removerAcesso(u: UsuarioLogado, acessoId: string) {
  exigirPerfilAdmin(u);
  await banco().transaction(async (tx) => {
    const [a] = await tx
      .select({ id: empresaAcessos.id, empresaId: empresaAcessos.empresaId, tipo: empresaAcessos.tipo, area: empresaAcessos.area, nome: usuarios.nome })
      .from(empresaAcessos)
      .innerJoin(usuarios, eq(usuarios.id, empresaAcessos.usuarioId))
      .where(eq(empresaAcessos.id, acessoId));
    if (!a) throw new ErroValidacao("Acesso não encontrado.");
    await tx.delete(empresaAcessos).where(eq(empresaAcessos.id, acessoId));
    await registrarAtividade(
      u,
      {
        acao: "carteira.removida",
        entidade: "empresa",
        entidadeId: a.empresaId,
        empresaId: a.empresaId,
        descricao: `${a.nome} removido(a) ${a.tipo === "carteira" ? "da carteira" : "dos acessos liberados"}.`,
        antes: { usuario: a.nome, tipo: a.tipo, area: a.area },
        depois: null,
      },
      tx,
    );
  });
}

/** Empresas sem nenhum responsável na carteira (só admin). */
export async function contarEmpresasSemResponsavel(u: UsuarioLogado) {
  if (u.perfil !== "admin") return 0;
  const [r] = await banco()
    .select({ n: sql<number>`count(*)::int` })
    .from(empresas)
    .where(
      and(
        sql`${empresas.situacao} = 'ativa'`,
        sql`NOT EXISTS (SELECT 1 FROM ${empresaAcessos} a WHERE a.empresa_id = ${ref(empresas.id)} AND a.tipo = 'carteira')`,
      ),
    );
  return r.n;
}

