import { and, eq, sql } from "drizzle-orm";
import { banco } from "@/db";
import { ref } from "@/db/ref";
import { documentos, empresas, obrigacoes } from "@/db/esquema";
import { hojeISO, somarDias } from "@/lib/datas";
import { filtroDocumento, filtroEmpresa, type UsuarioLogado } from "@/modulos/acesso/regras";
import { atividadesRecentes } from "@/modulos/auditoria/consultas";
import { listarDocumentos, contarDocumentosPorStatus } from "@/modulos/documentos/servico";
import { contarEmpresasSemResponsavel } from "@/modulos/empresas/servico";
import { listarObrigacoes, resumoPorResponsavel } from "@/modulos/obrigacoes/servico";

/** Tudo o que o dashboard precisa — sempre filtrado pelo acesso do usuário. */
export async function dadosDashboard(u: UsuarioLogado) {
  const hoje = hojeISO();
  const [recentes, triagem, problemas, atrasadas, semana, porStatus, comPendencia, atividades, porResponsavel, semResponsavel] =
    await Promise.all([
      listarDocumentos(u, {}, 8),
      listarDocumentos(u, { status: "aguardando_identificacao" }, 8),
      banco()
        .select({ id: documentos.id, nomeOriginal: documentos.nomeOriginal, status: documentos.status, verificacao: documentos.verificacao, criadoEm: documentos.criadoEm })
        .from(documentos)
        .where(and(filtroDocumento(u), sql`${documentos.status} IN ('com_problema','pendente_resolucao')`))
        .orderBy(sql`${documentos.criadoEm} DESC`)
        .limit(8),
      listarObrigacoes(u, { situacao: "atrasadas" }, 10),
      listarObrigacoes(u, { situacao: "semana" }, 10),
      contarDocumentosPorStatus(u),
      empresasComPendencia(u, hoje),
      atividadesRecentes(u, 12),
      resumoPorResponsavel(u),
      contarEmpresasSemResponsavel(u),
    ]);
  return { recentes, triagem, problemas, atrasadas, semana, porStatus, comPendencia, atividades, porResponsavel, semResponsavel };
}

async function empresasComPendencia(u: UsuarioLogado, hoje: string) {
  const semana = somarDias(hoje, 7);
  return banco()
    .select({
      id: empresas.id,
      razaoSocial: empresas.razaoSocial,
      atrasadas: sql<number>`(SELECT count(*)::int FROM ${obrigacoes} o WHERE o.empresa_id = ${ref(empresas.id)} AND o.status = 'pendente' AND o.vencimento < ${hoje})`,
      semana: sql<number>`(SELECT count(*)::int FROM ${obrigacoes} o WHERE o.empresa_id = ${ref(empresas.id)} AND o.status = 'pendente' AND o.vencimento BETWEEN ${hoje} AND ${semana})`,
      documentos: sql<number>`(SELECT count(*)::int FROM ${documentos} d WHERE d.empresa_id = ${ref(empresas.id)} AND d.status IN ('com_problema','pendente_resolucao','aguardando_conferencia'))`,
    })
    .from(empresas)
    .where(and(filtroEmpresa(u, empresas.id), eq(empresas.situacao, "ativa")))
    .then((linhas) =>
      linhas
        .filter((l) => l.atrasadas + l.semana + l.documentos > 0)
        .sort((a, b) => b.atrasadas - a.atrasadas || b.semana - a.semana || b.documentos - a.documentos)
        .slice(0, 10),
    );
}

