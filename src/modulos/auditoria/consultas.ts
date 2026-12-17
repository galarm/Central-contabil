import { and, desc, eq, ilike, isNull, or, sql } from "drizzle-orm";
import { banco } from "@/db";
import { ref } from "@/db/ref";
import { atividades, documentos } from "@/db/esquema";
import { ehAdmin, filtroEmpresa, type UsuarioLogado } from "@/modulos/acesso/regras";

/**
 * Atividades visíveis: admin vê tudo; colaborador vê as das empresas que acessa
 * e as dos documentos sem empresa que ele mesmo enviou.
 */
function filtroAtividade(u: UsuarioLogado) {
  if (ehAdmin(u)) return sql`true`;
  return or(
    filtroEmpresa(u, atividades.empresaId),
    and(
      isNull(atividades.empresaId),
      sql`${ref(atividades.documentoId)} IN (SELECT ${documentos.id} FROM ${documentos} WHERE ${documentos.empresaId} IS NULL AND ${documentos.criadoPor} = ${u.id})`,
    ),
  )!;
}

export async function atividadesRecentes(u: UsuarioLogado, limite = 15, filtros: { busca?: string; entidade?: string } = {}) {
  const condicoes = [filtroAtividade(u)];
  if (filtros.busca?.trim()) {
    const t = `%${filtros.busca.trim()}%`;
    condicoes.push(or(ilike(atividades.descricao, t), ilike(atividades.usuarioNome, t))!);
  }
  if (filtros.entidade) condicoes.push(eq(atividades.entidade, filtros.entidade));
  return banco()
    .select()
    .from(atividades)
    .where(and(...condicoes))
    .orderBy(desc(atividades.criadoEm), desc(atividades.id))
    .limit(limite);
}
