/**
 * Registro de atividades (auditoria simples, só inserção).
 * Guarda quem, quando, o quê e os valores antes/depois — nunca senhas ou tokens.
 */
import { banco, type BancoDados } from "@/db";
import { atividades } from "@/db/esquema";
import type { UsuarioLogado } from "@/modulos/acesso/regras";

type Transacao = Parameters<Parameters<BancoDados["transaction"]>[0]>[0];
export type Executor = BancoDados | Transacao;

const CAMPOS_SECRETOS = /senha|hash|token|segredo|secret|password/i;

/** Remove campos sensíveis e converte datas para texto. */
export function limparParaAuditoria(obj: Record<string, unknown> | null | undefined) {
  if (!obj) return null;
  const saida: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(obj)) {
    if (CAMPOS_SECRETOS.test(k)) continue;
    if (k === "criadoEm" || k === "atualizadoEm") continue;
    saida[k] = v instanceof Date ? v.toISOString() : v;
  }
  return saida;
}

/** Mantém só os campos que mudaram (para "antes" e "depois"). */
export function diferenca(antes: Record<string, unknown>, depois: Record<string, unknown>) {
  const a = limparParaAuditoria(antes)!;
  const d = limparParaAuditoria(depois)!;
  const ra: Record<string, unknown> = {};
  const rd: Record<string, unknown> = {};
  for (const k of new Set([...Object.keys(a), ...Object.keys(d)])) {
    if (JSON.stringify(a[k]) !== JSON.stringify(d[k])) {
      ra[k] = a[k] ?? null;
      rd[k] = d[k] ?? null;
    }
  }
  return { antes: ra, depois: rd, mudou: Object.keys(rd).length > 0 };
}

export type NovaAtividade = {
  acao: string; // ex.: "empresa.criada", "documento.status"
  entidade: "empresa" | "documento" | "obrigacao" | "regra_obrigacao" | "usuario" | "sessao";
  entidadeId?: string | null;
  empresaId?: string | null;
  documentoId?: string | null;
  descricao: string;
  antes?: Record<string, unknown> | null;
  depois?: Record<string, unknown> | null;
};

export async function registrarAtividade(
  usuario: Pick<UsuarioLogado, "id" | "nome"> | null,
  a: NovaAtividade,
  executor: Executor = banco(),
) {
  await executor.insert(atividades).values({
    usuarioId: usuario?.id ?? null,
    usuarioNome: usuario?.nome ?? "Sistema",
    acao: a.acao,
    entidade: a.entidade,
    entidadeId: a.entidadeId ?? null,
    empresaId: a.empresaId ?? null,
    documentoId: a.documentoId ?? null,
    descricao: a.descricao,
    antes: limparParaAuditoria(a.antes ?? null),
    depois: limparParaAuditoria(a.depois ?? null),
  });
}
