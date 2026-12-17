import { createHash, randomUUID } from "node:crypto";
import { readFile } from "node:fs/promises";
import { and, asc, desc, eq, ilike, isNull, ne, sql } from "drizzle-orm";
import { z } from "zod";
import { banco } from "@/db";
import { atividades, documentos, empresas, usuarios } from "@/db/esquema";
import { env } from "@/lib/env";
import { ErroValidacao } from "@/lib/erros";
import {
  ErroAcesso,
  ehAdmin,
  exigirAcessoEmpresa,
  exigirPerfilAdmin,
  filtroDocumento,
  podeAcessarEmpresa,
  type UsuarioLogado,
} from "@/modulos/acesso/regras";
import { registrarAtividade, type Executor } from "@/modulos/auditoria/registrar";
import { obterAntivirus } from "./antivirus";
import { caminhoArquivo, gravarNaQuarentena, lerDefinitivo, moverParaDefinitivo } from "./armazenamento";
import { podeMudarStatus, STATUS_DOCUMENTO, type StatusDocumento } from "./status";
import { validarTipoArquivo } from "./tipo-arquivo";

export const TIPOS_DOCUMENTO = {
  nota_fiscal: "Nota fiscal",
  extrato_bancario: "Extrato bancário",
  folha_pagamento: "Folha / documentos de pessoal",
  guia_imposto: "Guia de imposto",
  comprovante: "Comprovante de pagamento",
  contrato: "Contrato / alteração contratual",
  relatorio: "Relatório",
  outro: "Outro",
} as const;

export const CANAIS = {
  whatsapp: "WhatsApp",
  email: "E-mail",
  pessoalmente: "Entregue pessoalmente",
  correio: "Correio",
  outro: "Outro",
} as const;

export const VERIFICACOES = {
  pendente: "Verificando",
  limpo: "Liberado",
  infectado: "Bloqueado (ameaça)",
  indisponivel: "Aguardando antivírus",
  rejeitado: "Recusado (tipo/tamanho)",
} as const;

const tipoZ = z.enum(Object.keys(TIPOS_DOCUMENTO) as [keyof typeof TIPOS_DOCUMENTO]);
const canalZ = z.enum(Object.keys(CANAIS) as [keyof typeof CANAIS]);
const competenciaZ = z
  .string()
  .trim()
  .transform((v) => (v === "" ? null : v))
  .nullable()
  .optional()
  .refine((v) => !v || /^\d{4}-(0[1-9]|1[0-2])$/.test(v), "Competência inválida (use AAAA-MM).");
const textoOpcional = z
  .string()
  .trim()
  .transform((v) => (v === "" ? null : v))
  .nullable()
  .optional();

const esquemaEnvio = z.object({
  empresaId: z
    .string()
    .transform((v) => (v === "" ? null : v))
    .nullable()
    .optional()
    .refine((v) => !v || z.uuid().safeParse(v).success, "Empresa inválida."),
  tipo: tipoZ,
  competencia: competenciaZ,
  canalOrigem: canalZ,
  enviadoPor: textoOpcional,
  observacao: textoOpcional,
});

export type ResultadoEnvio = {
  documentoId: string;
  verificacao: keyof typeof VERIFICACOES;
  mensagem: string;
  duplicado: null | { id: string | null; descricao: string };
};

type Doc = typeof documentos.$inferSelect;

async function registrarMudanca(
  u: UsuarioLogado | null,
  doc: Pick<Doc, "id" | "empresaId">,
  acao: string,
  descricao: string,
  antes: Record<string, unknown> | null,
  depois: Record<string, unknown> | null,
  tx: Executor,
) {
  await registrarAtividade(
    u,
    { acao, entidade: "documento", entidadeId: doc.id, documentoId: doc.id, empresaId: doc.empresaId, descricao, antes, depois },
    tx,
  );
}

/**
 * Envio manual de documento.
 * Fluxo: grava na quarentena → valida tipo real e tamanho → antivírus →
 * só se estiver limpo vai para o armazenamento definitivo.
 */
export async function enviarDocumento(
  u: UsuarioLogado,
  arquivo: { nome: string; conteudo: Buffer },
  dados: z.input<typeof esquemaEnvio>,
): Promise<ResultadoEnvio> {
  const d = esquemaEnvio.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  if (d.data.empresaId) await exigirAcessoEmpresa(u, d.data.empresaId);

  const maxBytes = env().MAX_UPLOAD_MB * 1024 * 1024;
  if (arquivo.conteudo.length > maxBytes)
    throw new ErroValidacao(`Arquivo maior que o limite de ${env().MAX_UPLOAD_MB} MB.`);
  if (arquivo.conteudo.length === 0) throw new ErroValidacao("O arquivo está vazio.");

  const nomeOriginal = arquivo.nome.replace(/[\\/]/g, "_").slice(0, 200) || "arquivo";
  const sha256 = createHash("sha256").update(arquivo.conteudo).digest("hex");
  const id = randomUUID();
  const nomeInterno = randomUUID();
  const db = banco();

  // Duplicatas: mesmo conteúdo (hash) já recebido antes.
  const [original] = await db
    .select({ id: documentos.id, empresaId: documentos.empresaId, nome: documentos.nomeOriginal, criadoEm: documentos.criadoEm })
    .from(documentos)
    .where(eq(documentos.sha256, sha256))
    .orderBy(asc(documentos.criadoEm))
    .limit(1);

  // 1) Registro inicial: recebido, em quarentena, verificação pendente.
  await db.transaction(async (tx) => {
    await tx.insert(documentos).values({
      id,
      empresaId: d.data.empresaId ?? null,
      tipo: d.data.tipo,
      competencia: d.data.competencia ?? null,
      canalOrigem: d.data.canalOrigem,
      enviadoPor: d.data.enviadoPor ?? null,
      observacao: d.data.observacao ?? null,
      nomeOriginal,
      tamanho: arquivo.conteudo.length,
      sha256,
      duplicadoDe: original?.id ?? null,
      nomeArquivoInterno: nomeInterno,
      criadoPor: u.id,
    });
    await registrarMudanca(
      u,
      { id, empresaId: d.data.empresaId ?? null },
      "documento.recebido",
      `Documento "${nomeOriginal}" recebido via ${CANAIS[d.data.canalOrigem]}${d.data.enviadoPor ? ` (enviado por ${d.data.enviadoPor})` : ""}.`,
      null,
      { nomeOriginal, tipo: d.data.tipo, competencia: d.data.competencia ?? null, canalOrigem: d.data.canalOrigem, tamanho: arquivo.conteudo.length, sha256, status: "recebido", local: "quarentena" },
      tx,
    );
  });

  let duplicado: ResultadoEnvio["duplicado"] = null;
  if (original) {
    const visivel = original.empresaId ? await podeAcessarEmpresa(u, original.empresaId) : ehAdmin(u);
    duplicado = visivel
      ? { id: original.id, descricao: `Este arquivo é idêntico a "${original.nome}", já recebido antes.` }
      : { id: null, descricao: "Já existe um arquivo idêntico no sistema (de uma empresa que você não acessa)." };
  }

  // 2) Quarentena. Se o Windows/Defender bloquear a gravação, o arquivo é tratado como ameaça.
  try {
    await gravarNaQuarentena(nomeInterno, arquivo.conteudo);
  } catch (e) {
    const detalhe = `Gravação bloqueada (${(e as NodeJS.ErrnoException).code ?? "erro"}) — provável ação do antivírus em tempo real.`;
    await concluirVerificacao(null, id, "infectado", detalhe);
    return { documentoId: id, verificacao: "infectado", mensagem: detalhe, duplicado };
  }

  const resultado = await processarQuarentena(id, arquivo.conteudo);
  return { documentoId: id, ...resultado, duplicado };
}

/** Valida tipo e passa no antivírus o arquivo que está na quarentena. */
async function processarQuarentena(
  id: string,
  conteudo: Buffer,
): Promise<{ verificacao: keyof typeof VERIFICACOES; mensagem: string }> {
  const [doc] = await banco().select().from(documentos).where(eq(documentos.id, id));
  const tipo = await validarTipoArquivo(doc.nomeOriginal, conteudo);
  if (!tipo.ok) {
    await concluirVerificacao(null, id, "rejeitado", tipo.motivo);
    return { verificacao: "rejeitado", mensagem: tipo.motivo };
  }
  await banco().update(documentos).set({ mime: tipo.mime }).where(eq(documentos.id, id));

  const antivirus = obterAntivirus();
  let r;
  try {
    r = await antivirus.verificar(caminhoArquivo("quarentena", doc.nomeArquivoInterno));
  } catch (e) {
    r = { status: "indisponivel" as const, detalhe: `Falha ao chamar o antivírus: ${(e as Error).message}` };
  }
  await concluirVerificacao(null, id, r.status, `${antivirus.nome}: ${r.detalhe}`);
  return { verificacao: r.status, mensagem: r.detalhe };
}

/** Aplica o resultado da verificação: só "limpo" sai da quarentena. */
async function concluirVerificacao(
  u: UsuarioLogado | null,
  id: string,
  verificacao: "limpo" | "infectado" | "indisponivel" | "rejeitado",
  detalhe: string,
) {
  const [doc] = await banco().select().from(documentos).where(eq(documentos.id, id));
  if (verificacao === "limpo") await moverParaDefinitivo(doc.nomeArquivoInterno);

  const novoStatus: StatusDocumento =
    verificacao === "limpo"
      ? doc.empresaId
        ? "vinculado"
        : "aguardando_identificacao"
      : verificacao === "indisponivel"
        ? "pendente_resolucao"
        : "com_problema";

  await banco().transaction(async (tx) => {
    await tx
      .update(documentos)
      .set({
        verificacao,
        verificacaoDetalhe: detalhe,
        status: novoStatus,
        local: verificacao === "limpo" ? "definitivo" : "quarentena",
        atualizadoEm: new Date(),
      })
      .where(eq(documentos.id, id));
    const textos = {
      limpo: "Arquivo liberado pela verificação e movido para o armazenamento definitivo.",
      infectado: "ARQUIVO BLOQUEADO: ameaça detectada. Continua em quarentena e não pode ser baixado.",
      indisponivel: "Antivírus indisponível: o arquivo continua em quarentena até nova verificação.",
      rejeitado: "Arquivo recusado na validação de tipo. Continua em quarentena.",
    };
    await registrarMudanca(
      u,
      doc,
      "documento.verificacao",
      `${textos[verificacao]} ${detalhe}`,
      { verificacao: doc.verificacao, status: doc.status, local: doc.local },
      { verificacao, status: novoStatus, local: verificacao === "limpo" ? "definitivo" : "quarentena" },
      tx,
    );
  });
}

/** Nova tentativa de verificação para arquivo que ficou aguardando o antivírus. Só admin. */
export async function verificarNovamente(u: UsuarioLogado, id: string) {
  exigirPerfilAdmin(u);
  const [doc] = await banco().select().from(documentos).where(eq(documentos.id, id));
  if (!doc) throw new ErroValidacao("Documento não encontrado.");
  if (doc.verificacao !== "indisponivel" && doc.verificacao !== "pendente")
    throw new ErroValidacao("Só é possível verificar novamente arquivos que aguardam o antivírus.");
  let conteudo: Buffer;
  try {
    conteudo = await readFile(caminhoArquivo("quarentena", doc.nomeArquivoInterno));
  } catch {
    await concluirVerificacao(u, id, "infectado", "O arquivo sumiu da quarentena (provável remoção pelo antivírus).");
    return;
  }
  await registrarMudanca(u, doc, "documento.reverificacao", "Nova verificação de segurança solicitada.", null, null, banco());
  await processarQuarentena(id, conteudo);
}

// ------------------------------------------------------------------ consultas
export type FiltrosDocumento = {
  empresaId?: string;
  competencia?: string;
  tipo?: string;
  status?: string;
  nome?: string;
  semEmpresa?: boolean;
};

export async function listarDocumentos(u: UsuarioLogado, f: FiltrosDocumento = {}, limite = 200) {
  const condicoes = [filtroDocumento(u)];
  if (f.empresaId && z.uuid().safeParse(f.empresaId).success) condicoes.push(eq(documentos.empresaId, f.empresaId));
  if (f.semEmpresa) condicoes.push(isNull(documentos.empresaId));
  if (f.competencia && /^\d{4}-\d{2}$/.test(f.competencia)) condicoes.push(eq(documentos.competencia, f.competencia));
  if (f.tipo && f.tipo in TIPOS_DOCUMENTO) condicoes.push(eq(documentos.tipo, f.tipo));
  if (f.status && f.status in STATUS_DOCUMENTO) condicoes.push(eq(documentos.status, f.status as StatusDocumento));
  if (f.nome?.trim()) condicoes.push(ilike(documentos.nomeOriginal, `%${f.nome.trim()}%`));

  return banco()
    .select({
      id: documentos.id,
      nomeOriginal: documentos.nomeOriginal,
      tipo: documentos.tipo,
      competencia: documentos.competencia,
      status: documentos.status,
      verificacao: documentos.verificacao,
      canalOrigem: documentos.canalOrigem,
      duplicadoDe: documentos.duplicadoDe,
      criadoEm: documentos.criadoEm,
      empresaId: documentos.empresaId,
      empresaNome: empresas.razaoSocial,
      criadoPorNome: usuarios.nome,
    })
    .from(documentos)
    .leftJoin(empresas, eq(empresas.id, documentos.empresaId))
    .innerJoin(usuarios, eq(usuarios.id, documentos.criadoPor))
    .where(and(...condicoes))
    .orderBy(desc(documentos.criadoEm))
    .limit(limite);
}

/** Documento com detalhes. null se não existir ou se o usuário não puder vê-lo. */
export async function obterDocumento(u: UsuarioLogado, id: string) {
  if (!z.uuid().safeParse(id).success) return null;
  const [doc] = await banco()
    .select({ doc: documentos, empresaNome: empresas.razaoSocial, criadoPorNome: usuarios.nome })
    .from(documentos)
    .leftJoin(empresas, eq(empresas.id, documentos.empresaId))
    .innerJoin(usuarios, eq(usuarios.id, documentos.criadoPor))
    .where(and(eq(documentos.id, id), filtroDocumento(u)));
  if (!doc) return null;

  // Outros arquivos idênticos que o usuário também pode ver.
  const iguais = await banco()
    .select({ id: documentos.id, nomeOriginal: documentos.nomeOriginal, criadoEm: documentos.criadoEm })
    .from(documentos)
    .where(and(eq(documentos.sha256, doc.doc.sha256), ne(documentos.id, id), filtroDocumento(u)))
    .orderBy(asc(documentos.criadoEm));
  return { ...doc.doc, empresaNome: doc.empresaNome, criadoPorNome: doc.criadoPorNome, iguais };
}

export async function linhaDoTempoDocumento(u: UsuarioLogado, id: string) {
  const doc = await obterDocumento(u, id);
  if (!doc) throw new ErroAcesso("Documento não encontrado.");
  return banco()
    .select()
    .from(atividades)
    .where(eq(atividades.documentoId, id))
    .orderBy(desc(atividades.criadoEm), desc(atividades.id));
}

// ------------------------------------------------------------------ ações
async function carregarParaAlterar(u: UsuarioLogado, id: string) {
  const doc = await obterDocumento(u, id);
  if (!doc) throw new ErroAcesso("Documento não encontrado.");
  return doc;
}

export async function mudarStatusDocumento(u: UsuarioLogado, id: string, novoBruto: string, comentario?: string) {
  const doc = await carregarParaAlterar(u, id);
  if (!(novoBruto in STATUS_DOCUMENTO)) throw new ErroValidacao("Status inválido.");
  const novo = novoBruto as StatusDocumento;
  const erro = podeMudarStatus(doc, novo);
  if (erro) throw new ErroValidacao(erro);
  const obs = comentario?.trim() || null;
  await banco().transaction(async (tx) => {
    await tx.update(documentos).set({ status: novo, atualizadoEm: new Date() }).where(eq(documentos.id, id));
    await registrarMudanca(
      u,
      doc,
      "documento.status",
      `Status: ${STATUS_DOCUMENTO[doc.status]} → ${STATUS_DOCUMENTO[novo]}${obs ? `. Comentário: ${obs}` : "."}`,
      { status: doc.status },
      { status: novo, comentario: obs },
      tx,
    );
  });
}

/** Triagem: liga um documento sem empresa a uma empresa. */
export async function triarDocumento(
  u: UsuarioLogado,
  id: string,
  dados: { empresaId: string; tipo?: string; competencia?: string },
) {
  const doc = await carregarParaAlterar(u, id);
  if (doc.empresaId) throw new ErroValidacao("Este documento já está vinculado a uma empresa.");
  if (doc.verificacao !== "limpo") throw new ErroValidacao("Arquivo não liberado pela verificação de segurança.");
  if (!z.uuid().safeParse(dados.empresaId).success) throw new ErroValidacao("Escolha a empresa.");
  await exigirAcessoEmpresa(u, dados.empresaId);
  const tipo = dados.tipo && dados.tipo in TIPOS_DOCUMENTO ? dados.tipo : doc.tipo;
  const comp = competenciaZ.safeParse(dados.competencia ?? "");
  if (!comp.success) throw new ErroValidacao(comp.error.issues[0].message);
  const competencia = comp.data ?? doc.competencia;
  const [empresa] = await banco().select({ nome: empresas.razaoSocial }).from(empresas).where(eq(empresas.id, dados.empresaId));

  await banco().transaction(async (tx) => {
    await tx
      .update(documentos)
      .set({ empresaId: dados.empresaId, tipo, competencia, status: "vinculado", atualizadoEm: new Date() })
      .where(eq(documentos.id, id));
    await registrarMudanca(
      u,
      { id, empresaId: dados.empresaId },
      "documento.triado",
      `Triagem: empresa identificada (${empresa.nome}) e documento vinculado. Status: ${STATUS_DOCUMENTO[doc.status]} → ${STATUS_DOCUMENTO.vinculado}.`,
      { empresaId: null, tipo: doc.tipo, competencia: doc.competencia, status: doc.status },
      { empresaId: dados.empresaId, empresa: empresa.nome, tipo, competencia, status: "vinculado" },
      tx,
    );
  });
}

/** Corrige tipo, competência e observação. */
export async function atualizarDadosDocumento(
  u: UsuarioLogado,
  id: string,
  dados: { tipo: string; competencia: string; observacao: string },
) {
  const doc = await carregarParaAlterar(u, id);
  const tipo = tipoZ.safeParse(dados.tipo);
  const comp = competenciaZ.safeParse(dados.competencia);
  if (!tipo.success) throw new ErroValidacao("Tipo inválido.");
  if (!comp.success) throw new ErroValidacao(comp.error.issues[0].message);
  const novo = { tipo: tipo.data, competencia: comp.data ?? null, observacao: dados.observacao.trim() || null };
  const antes = { tipo: doc.tipo, competencia: doc.competencia, observacao: doc.observacao };
  if (JSON.stringify(novo) === JSON.stringify(antes)) return;
  await banco().transaction(async (tx) => {
    await tx.update(documentos).set({ ...novo, atualizadoEm: new Date() }).where(eq(documentos.id, id));
    await registrarMudanca(u, doc, "documento.alterado", "Dados do documento corrigidos.", antes, novo, tx);
  });
}

/** Arquivo para download: exige acesso, verificação limpa e armazenamento definitivo. */
export async function arquivoParaDownload(u: UsuarioLogado, id: string) {
  const doc = await obterDocumento(u, id);
  if (!doc) return null;
  if (doc.verificacao !== "limpo" || doc.local !== "definitivo")
    throw new ErroValidacao("Este arquivo não foi liberado pela verificação de segurança.");
  const conteudo = await lerDefinitivo(doc.nomeArquivoInterno);
  await registrarMudanca(u, doc, "documento.baixado", `Arquivo baixado por ${u.nome}.`, null, null, banco());
  return { conteudo, nome: doc.nomeOriginal, mime: doc.mime ?? "application/octet-stream" };
}

/** Contagens por status (para o dashboard), respeitando o acesso. */
export async function contarDocumentosPorStatus(u: UsuarioLogado) {
  const linhas = await banco()
    .select({ status: documentos.status, n: sql<number>`count(*)::int` })
    .from(documentos)
    .where(filtroDocumento(u))
    .groupBy(documentos.status);
  return Object.fromEntries(linhas.map((l) => [l.status, l.n])) as Partial<Record<StatusDocumento, number>>;
}

