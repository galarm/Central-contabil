import { and, asc, desc, eq, gte, lt, lte, sql } from "drizzle-orm";
import { z } from "zod";
import { banco } from "@/db";
import { ref } from "@/db/ref";
import { empresaAcessos, empresaRegimes, empresas, obrigacaoRegras, obrigacoes, usuarios } from "@/db/esquema";
import { formatarCompetencia, formatarData, hojeISO, somarDias } from "@/lib/datas";
import { ErroValidacao } from "@/lib/erros";
import { ErroAcesso, exigirPerfilAdmin, filtroEmpresa, podeAcessarEmpresa, type UsuarioLogado } from "@/modulos/acesso/regras";
import { diferenca, registrarAtividade } from "@/modulos/auditoria/registrar";
import { REGIMES, regimeNaCompetencia, type Regime } from "@/modulos/empresas/regimes";
import { areaDoTipo, calcularVencimento, competenciaValida, regraValidaNaCompetencia } from "./vencimento";

export const TIPOS_OBRIGACAO = { fiscal: "Fiscal", contabil: "Contábil", trabalhista: "Trabalhista" } as const;
export const AJUSTES = {
  postergar: "Fim de semana → próximo dia útil",
  antecipar: "Fim de semana → dia útil anterior",
  manter: "Manter a data",
} as const;

// ------------------------------------------------------------------ catálogo (admin)
const competenciaZ = z.string().refine(competenciaValida, "Competência inválida (use AAAA-MM).");
const esquemaRegra = z
  .object({
    nome: z.string().trim().min(2, "Informe o nome."),
    tipo: z.enum(["fiscal", "contabil", "trabalhista"]),
    regimes: z.array(z.enum(Object.keys(REGIMES) as [Regime])).min(1, "Marque pelo menos um regime."),
    diaVencimento: z.coerce.number().int().min(1).max(31),
    mesesAposCompetencia: z.coerce.number().int().min(0).max(12),
    ajusteDiaUtil: z.enum(["antecipar", "postergar", "manter"]),
    vigenciaInicio: competenciaZ,
    vigenciaFim: z
      .string()
      .transform((v) => (v === "" ? null : v))
      .nullable()
      .refine((v) => v === null || competenciaValida(v), "Fim da vigência inválido."),
    ativa: z.boolean(),
    descricao: z
      .string()
      .trim()
      .transform((v) => (v === "" ? null : v))
      .nullable(),
  })
  .refine((r) => r.vigenciaFim === null || r.vigenciaFim >= r.vigenciaInicio, "O fim da vigência é anterior ao início.");

export type DadosRegra = z.input<typeof esquemaRegra>;

export async function listarRegras() {
  return banco().select().from(obrigacaoRegras).orderBy(desc(obrigacaoRegras.ativa), asc(obrigacaoRegras.nome), desc(obrigacaoRegras.vigenciaInicio));
}

export async function obterRegra(id: string) {
  if (!z.uuid().safeParse(id).success) return null;
  const [r] = await banco().select().from(obrigacaoRegras).where(eq(obrigacaoRegras.id, id));
  return r ?? null;
}

export async function salvarRegra(u: UsuarioLogado, id: string | null, dados: DadosRegra) {
  exigirPerfilAdmin(u);
  const d = esquemaRegra.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  return banco().transaction(async (tx) => {
    if (!id) {
      const [nova] = await tx.insert(obrigacaoRegras).values(d.data).returning();
      await registrarAtividade(u, { acao: "regra.criada", entidade: "regra_obrigacao", entidadeId: nova.id, descricao: `Obrigação "${nova.nome}" adicionada ao catálogo.`, depois: nova }, tx);
      return nova;
    }
    const [antes] = await tx.select().from(obrigacaoRegras).where(eq(obrigacaoRegras.id, id));
    if (!antes) throw new ErroValidacao("Regra não encontrada.");
    const [depois] = await tx.update(obrigacaoRegras).set({ ...d.data, atualizadoEm: new Date() }).where(eq(obrigacaoRegras.id, id)).returning();
    const dif = diferenca(antes, depois);
    if (dif.mudou)
      await registrarAtividade(u, { acao: "regra.alterada", entidade: "regra_obrigacao", entidadeId: id, descricao: `Regra "${depois.nome}" alterada.`, antes: dif.antes, depois: dif.depois }, tx);
    return depois;
  });
}

// ------------------------------------------------------------------ geração mensal
/**
 * Gera as obrigações de uma competência para todas as empresas ativas,
 * conforme o regime vigente NAQUELA competência e as regras válidas nela.
 * Pode rodar várias vezes: o que já existe não é duplicado.
 */
export async function gerarObrigacoes(u: UsuarioLogado, competencia: string) {
  exigirPerfilAdmin(u);
  if (!competenciaValida(competencia)) throw new ErroValidacao("Competência inválida (use AAAA-MM).");
  const db = banco();
  const [listaEmpresas, historicos, regras, acessos] = await Promise.all([
    db.select({ id: empresas.id, nome: empresas.razaoSocial }).from(empresas).where(eq(empresas.situacao, "ativa")),
    db.select().from(empresaRegimes),
    db.select().from(obrigacaoRegras),
    db
      .select({ empresaId: empresaAcessos.empresaId, usuarioId: empresaAcessos.usuarioId, area: empresaAcessos.area, nome: usuarios.nome })
      .from(empresaAcessos)
      .innerJoin(usuarios, eq(usuarios.id, empresaAcessos.usuarioId))
      .where(and(eq(empresaAcessos.tipo, "carteira"), eq(usuarios.ativo, true)))
      .orderBy(asc(usuarios.nome)),
  ]);
  const regrasValidas = regras.filter((r) => regraValidaNaCompetencia(r, competencia));

  let criadas = 0;
  let existentes = 0;
  const semRegime: string[] = [];

  await db.transaction(async (tx) => {
    for (const e of listaEmpresas) {
      const regime = regimeNaCompetencia(historicos.filter((h) => h.empresaId === e.id), competencia);
      if (!regime) {
        semRegime.push(e.nome);
        continue;
      }
      for (const r of regrasValidas.filter((x) => x.regimes.includes(regime))) {
        const daEmpresa = acessos.filter((a) => a.empresaId === e.id);
        // Responsável: quem cuida da área da obrigação; senão "geral"; senão o primeiro da carteira.
        const resp =
          daEmpresa.find((a) => a.area === areaDoTipo(r.tipo)) ?? daEmpresa.find((a) => a.area === "geral") ?? daEmpresa[0];
        const vencimento = calcularVencimento(competencia, r);
        const [nova] = await tx
          .insert(obrigacoes)
          .values({ empresaId: e.id, regraId: r.id, competencia, vencimento, responsavelId: resp?.usuarioId ?? null })
          .onConflictDoNothing()
          .returning();
        if (!nova) {
          existentes++;
          continue;
        }
        criadas++;
        await registrarAtividade(
          u,
          {
            acao: "obrigacao.gerada",
            entidade: "obrigacao",
            entidadeId: nova.id,
            empresaId: e.id,
            descricao: `Obrigação ${r.nome} (${formatarCompetencia(competencia)}) gerada; vence em ${formatarData(vencimento)}${resp ? `; responsável ${resp.nome}` : "; sem responsável"}.`,
            depois: { regra: r.nome, competencia, vencimento, regime, responsavel: resp?.nome ?? null },
          },
          tx,
        );
      }
    }
  });
  return { criadas, existentes, semRegime };
}

// ------------------------------------------------------------------ consultas
export type FiltrosObrigacao = {
  competencia?: string;
  empresaId?: string;
  situacao?: "pendentes" | "atrasadas" | "semana" | "concluidas" | "todas";
  responsavelId?: string;
};

export async function listarObrigacoes(u: UsuarioLogado, f: FiltrosObrigacao = {}, limite = 500) {
  const hoje = hojeISO();
  const condicoes = [filtroEmpresa(u, obrigacoes.empresaId)];
  if (f.competencia && competenciaValida(f.competencia)) condicoes.push(eq(obrigacoes.competencia, f.competencia));
  if (f.empresaId && z.uuid().safeParse(f.empresaId).success) condicoes.push(eq(obrigacoes.empresaId, f.empresaId));
  if (f.responsavelId && z.uuid().safeParse(f.responsavelId).success) condicoes.push(eq(obrigacoes.responsavelId, f.responsavelId));
  switch (f.situacao ?? "pendentes") {
    case "pendentes":
      condicoes.push(eq(obrigacoes.status, "pendente"));
      break;
    case "atrasadas":
      condicoes.push(eq(obrigacoes.status, "pendente"), lt(obrigacoes.vencimento, hoje));
      break;
    case "semana":
      condicoes.push(eq(obrigacoes.status, "pendente"), gte(obrigacoes.vencimento, hoje), lte(obrigacoes.vencimento, somarDias(hoje, 7)));
      break;
    case "concluidas":
      condicoes.push(eq(obrigacoes.status, "concluida"));
      break;
  }
  const responsavel = sql<string | null>`(SELECT nome FROM ${usuarios} WHERE id = ${ref(obrigacoes.responsavelId)})`;
  const concluidaPor = sql<string | null>`(SELECT nome FROM ${usuarios} WHERE id = ${ref(obrigacoes.concluidaPor)})`;
  return banco()
    .select({
      id: obrigacoes.id,
      competencia: obrigacoes.competencia,
      vencimento: obrigacoes.vencimento,
      status: obrigacoes.status,
      concluidaEm: obrigacoes.concluidaEm,
      empresaId: obrigacoes.empresaId,
      empresaNome: empresas.razaoSocial,
      nome: obrigacaoRegras.nome,
      tipo: obrigacaoRegras.tipo,
      responsavelId: obrigacoes.responsavelId,
      responsavel,
      concluidaPor,
    })
    .from(obrigacoes)
    .innerJoin(empresas, eq(empresas.id, obrigacoes.empresaId))
    .innerJoin(obrigacaoRegras, eq(obrigacaoRegras.id, obrigacoes.regraId))
    .where(and(...condicoes))
    .orderBy(asc(obrigacoes.vencimento), asc(empresas.razaoSocial))
    .limit(limite);
}

async function carregarObrigacao(u: UsuarioLogado, id: string) {
  if (!z.uuid().safeParse(id).success) throw new ErroAcesso("Obrigação não encontrada.");
  const [o] = await banco()
    .select({ o: obrigacoes, nome: obrigacaoRegras.nome })
    .from(obrigacoes)
    .innerJoin(obrigacaoRegras, eq(obrigacaoRegras.id, obrigacoes.regraId))
    .where(eq(obrigacoes.id, id));
  if (!o || !(await podeAcessarEmpresa(u, o.o.empresaId))) throw new ErroAcesso("Obrigação não encontrada.");
  return o;
}

export async function concluirObrigacao(u: UsuarioLogado, id: string) {
  const { o, nome } = await carregarObrigacao(u, id);
  if (o.status === "concluida") throw new ErroValidacao("Esta obrigação já está concluída.");
  const agora = new Date();
  await banco().transaction(async (tx) => {
    await tx.update(obrigacoes).set({ status: "concluida", concluidaPor: u.id, concluidaEm: agora }).where(eq(obrigacoes.id, id));
    await registrarAtividade(
      u,
      {
        acao: "obrigacao.concluida",
        entidade: "obrigacao",
        entidadeId: id,
        empresaId: o.empresaId,
        descricao: `Obrigação ${nome} (${formatarCompetencia(o.competencia)}) marcada como concluída por ${u.nome}${o.vencimento < hojeISO() ? " — após o vencimento" : ""}.`,
        antes: { status: "pendente" },
        depois: { status: "concluida", concluidaPor: u.nome, concluidaEm: agora.toISOString() },
      },
      tx,
    );
  });
}

export async function reabrirObrigacao(u: UsuarioLogado, id: string) {
  const { o, nome } = await carregarObrigacao(u, id);
  if (o.status !== "concluida") throw new ErroValidacao("A obrigação não está concluída.");
  await banco().transaction(async (tx) => {
    await tx.update(obrigacoes).set({ status: "pendente", concluidaPor: null, concluidaEm: null }).where(eq(obrigacoes.id, id));
    await registrarAtividade(
      u,
      { acao: "obrigacao.reaberta", entidade: "obrigacao", entidadeId: id, empresaId: o.empresaId, descricao: `Obrigação ${nome} (${formatarCompetencia(o.competencia)}) reaberta por ${u.nome}.`, antes: { status: "concluida" }, depois: { status: "pendente" } },
      tx,
    );
  });
}

export async function mudarResponsavelObrigacao(u: UsuarioLogado, id: string, responsavelId: string | null) {
  exigirPerfilAdmin(u);
  const { o, nome } = await carregarObrigacao(u, id);
  const [novo] = responsavelId ? await banco().select().from(usuarios).where(eq(usuarios.id, responsavelId)) : [null];
  if (responsavelId && !novo) throw new ErroValidacao("Funcionário não encontrado.");
  await banco().transaction(async (tx) => {
    await tx.update(obrigacoes).set({ responsavelId }).where(eq(obrigacoes.id, id));
    await registrarAtividade(
      u,
      { acao: "obrigacao.responsavel", entidade: "obrigacao", entidadeId: id, empresaId: o.empresaId, descricao: `Responsável por ${nome} (${formatarCompetencia(o.competencia)}) alterado para ${novo?.nome ?? "ninguém"}.`, antes: { responsavelId: o.responsavelId }, depois: { responsavelId } },
      tx,
    );
  });
}

/** Resumo por responsável: pendentes, atrasadas e da semana. */
export async function resumoPorResponsavel(u: UsuarioLogado) {
  const hoje = hojeISO();
  const semana = somarDias(hoje, 7);
  return banco()
    .select({
      responsavelId: obrigacoes.responsavelId,
      responsavel: sql<string>`coalesce((SELECT nome FROM ${usuarios} WHERE id = ${ref(obrigacoes.responsavelId)}), 'Sem responsável')`,
      pendentes: sql<number>`count(*) FILTER (WHERE ${ref(obrigacoes.status)} = 'pendente')::int`,
      atrasadas: sql<number>`count(*) FILTER (WHERE ${ref(obrigacoes.status)} = 'pendente' AND ${ref(obrigacoes.vencimento)} < ${hoje})::int`,
      semana: sql<number>`count(*) FILTER (WHERE ${ref(obrigacoes.status)} = 'pendente' AND ${ref(obrigacoes.vencimento)} BETWEEN ${hoje} AND ${semana})::int`,
    })
    .from(obrigacoes)
    .where(filtroEmpresa(u, obrigacoes.empresaId))
    .groupBy(obrigacoes.responsavelId)
    .orderBy(sql`4 DESC`, sql`3 DESC`);
}

