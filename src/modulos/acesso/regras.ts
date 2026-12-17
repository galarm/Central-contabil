/**
 * REGRA CENTRAL DE ACESSO POR EMPRESA.
 *
 * - admin: vê e gerencia tudo.
 * - colaborador: vê apenas as empresas da sua carteira ou liberadas a ele
 *   (tabela empresa_acessos).
 *
 * Toda consulta que lista ou abre dados de empresas, documentos, obrigações
 * ou atividades DEVE usar as funções deste arquivo.
 */
import { and, eq, isNull, or, sql, type SQL } from "drizzle-orm";
import type { AnyPgColumn } from "drizzle-orm/pg-core";
import { banco } from "@/db";
import { ref } from "@/db/ref";
import { documentos, empresaAcessos } from "@/db/esquema";

export type UsuarioLogado = {
  id: string;
  nome: string;
  email: string;
  perfil: "admin" | "colaborador";
};

export class ErroAcesso extends Error {
  constructor(mensagem = "Você não tem acesso a esta empresa.") {
    super(mensagem);
    this.name = "ErroAcesso";
  }
}

export function ehAdmin(u: UsuarioLogado): boolean {
  return u.perfil === "admin";
}

/** Subconsulta com os ids das empresas que o colaborador pode ver. */
function empresasDoUsuario(u: UsuarioLogado) {
  return sql`(SELECT ${ref(empresaAcessos.empresaId)} FROM ${empresaAcessos} WHERE ${ref(empresaAcessos.usuarioId)} = ${u.id})`;
}

/**
 * Condição SQL para filtrar qualquer tabela que tenha uma coluna de empresa.
 * Para admin devolve uma condição sempre verdadeira.
 */
export function filtroEmpresa(u: UsuarioLogado, colunaEmpresaId: AnyPgColumn): SQL {
  if (ehAdmin(u)) return sql`true`;
  return sql`${ref(colunaEmpresaId)} IN ${empresasDoUsuario(u)}`;
}

/**
 * Documentos: os da empresa acessível; os SEM empresa (triagem) só para admin
 * ou para quem enviou.
 */
export function filtroDocumento(u: UsuarioLogado): SQL {
  if (ehAdmin(u)) return sql`true`;
  return or(
    filtroEmpresa(u, documentos.empresaId),
    and(isNull(documentos.empresaId), eq(documentos.criadoPor, u.id)),
  )!;
}

export async function podeAcessarEmpresa(u: UsuarioLogado, empresaId: string): Promise<boolean> {
  if (ehAdmin(u)) return true;
  const r = await banco()
    .select({ id: empresaAcessos.id })
    .from(empresaAcessos)
    .where(and(eq(empresaAcessos.usuarioId, u.id), eq(empresaAcessos.empresaId, empresaId)))
    .limit(1);
  return r.length > 0;
}

export async function exigirAcessoEmpresa(u: UsuarioLogado, empresaId: string): Promise<void> {
  if (!(await podeAcessarEmpresa(u, empresaId))) throw new ErroAcesso();
}

export function exigirPerfilAdmin(u: UsuarioLogado): void {
  if (!ehAdmin(u)) throw new ErroAcesso("Somente administradores podem fazer isso.");
}
