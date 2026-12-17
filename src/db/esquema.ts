/**
 * Esquema do banco de dados (Drizzle ORM).
 * Cada alteração aqui vira uma migração com "npm run db:gerar".
 */

import {
  bigint,
  bigserial,
  boolean,
  char,
  date,
  index,
  integer,
  jsonb,
  pgEnum,
  pgTable,
  text,
  timestamp,
  uniqueIndex,
  uuid,
} from "drizzle-orm/pg-core";

// ---------------------------------------------------------------- enums
export const perfilEnum = pgEnum("perfil", ["admin", "colaborador"]);
export const regimeEnum = pgEnum("regime", [
  "mei",
  "simples_nacional",
  "simples_hibrido",
  "lucro_presumido",
  "lucro_real",
]);
export const situacaoEmpresaEnum = pgEnum("situacao_empresa", ["ativa", "paralisada", "baixada"]);
export const tipoAcessoEnum = pgEnum("tipo_acesso", ["carteira", "liberado"]);
export const areaEnum = pgEnum("area", ["geral", "fiscal", "contabil", "pessoal"]);
export const statusDocumentoEnum = pgEnum("status_documento", [
  "recebido",
  "aguardando_identificacao",
  "identificado",
  "vinculado",
  "aguardando_conferencia",
  "processado",
  "com_problema",
  "pendente_resolucao",
]);
export const verificacaoEnum = pgEnum("verificacao_arquivo", [
  "pendente",
  "limpo",
  "infectado",
  "indisponivel",
  "rejeitado",
]);
export const localArquivoEnum = pgEnum("local_arquivo", ["quarentena", "definitivo"]);
export const canalOrigemEnum = pgEnum("canal_origem", [
  "whatsapp",
  "email",
  "pessoalmente",
  "correio",
  "outro",
]);
export const tipoObrigacaoEnum = pgEnum("tipo_obrigacao", ["fiscal", "contabil", "trabalhista"]);
export const statusObrigacaoEnum = pgEnum("status_obrigacao", ["pendente", "concluida"]);
export const ajusteDiaUtilEnum = pgEnum("ajuste_dia_util", ["antecipar", "postergar", "manter"]);

const criadoEm = () => timestamp("criado_em", { withTimezone: true }).notNull().defaultNow();
const atualizadoEm = () => timestamp("atualizado_em", { withTimezone: true }).notNull().defaultNow();

// ---------------------------------------------------------------- usuários
export const usuarios = pgTable("usuarios", {
  id: uuid("id").primaryKey().defaultRandom(),
  nome: text("nome").notNull(),
  email: text("email").notNull().unique(),
  senhaHash: text("senha_hash").notNull(),
  perfil: perfilEnum("perfil").notNull().default("colaborador"),
  ativo: boolean("ativo").notNull().default(true),
  criadoEm: criadoEm(),
  atualizadoEm: atualizadoEm(),
});

export const sessoes = pgTable(
  "sessoes",
  {
    // Guardamos só o hash do token; o token em si fica apenas no cookie do navegador.
    id: char("id", { length: 64 }).primaryKey(),
    usuarioId: uuid("usuario_id")
      .notNull()
      .references(() => usuarios.id, { onDelete: "cascade" }),
    expiraEm: timestamp("expira_em", { withTimezone: true }).notNull(),
    criadoEm: criadoEm(),
  },
  (t) => [index("sessoes_usuario_idx").on(t.usuarioId)],
);

// ---------------------------------------------------------------- empresas
export const empresas = pgTable("empresas", {
  id: uuid("id").primaryKey().defaultRandom(),
  razaoSocial: text("razao_social").notNull(),
  nomeFantasia: text("nome_fantasia"),
  cnpj: char("cnpj", { length: 14 }).notNull().unique(),
  codigoDominio: text("codigo_dominio"),
  situacao: situacaoEmpresaEnum("situacao").notNull().default("ativa"),
  observacoes: text("observacoes"),
  criadoEm: criadoEm(),
  atualizadoEm: atualizadoEm(),
});

export const empresaRegimes = pgTable(
  "empresa_regimes",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    empresaId: uuid("empresa_id")
      .notNull()
      .references(() => empresas.id),
    regime: regimeEnum("regime").notNull(),
    inicio: date("inicio").notNull(),
    fim: date("fim"),
    criadoEm: criadoEm(),
  },
  (t) => [index("empresa_regimes_empresa_idx").on(t.empresaId)],
);

export const empresaContatos = pgTable(
  "empresa_contatos",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    empresaId: uuid("empresa_id")
      .notNull()
      .references(() => empresas.id),
    nome: text("nome").notNull(),
    telefone: text("telefone"),
    email: text("email"),
    podeEnviar: text("pode_enviar"),
    ativo: boolean("ativo").notNull().default(true),
    criadoEm: criadoEm(),
  },
  (t) => [index("empresa_contatos_empresa_idx").on(t.empresaId)],
);

/** Carteira (responsáveis internos) e acessos liberados: quem pode ver cada empresa. */
export const empresaAcessos = pgTable(
  "empresa_acessos",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    empresaId: uuid("empresa_id")
      .notNull()
      .references(() => empresas.id),
    usuarioId: uuid("usuario_id")
      .notNull()
      .references(() => usuarios.id),
    tipo: tipoAcessoEnum("tipo").notNull().default("carteira"),
    area: areaEnum("area").notNull().default("geral"),
    criadoEm: criadoEm(),
  },
  (t) => [
    uniqueIndex("empresa_acessos_unico").on(t.empresaId, t.usuarioId),
    index("empresa_acessos_usuario_idx").on(t.usuarioId),
  ],
);

// ---------------------------------------------------------------- atividades (auditoria)
/** Só inserção. Um gatilho no banco impede UPDATE e DELETE nesta tabela. */
export const atividades = pgTable(
  "atividades",
  {
    id: bigserial("id", { mode: "number" }).primaryKey(),
    criadoEm: criadoEm(),
    usuarioId: uuid("usuario_id"),
    usuarioNome: text("usuario_nome"),
    acao: text("acao").notNull(),
    entidade: text("entidade").notNull(),
    entidadeId: text("entidade_id"),
    empresaId: uuid("empresa_id"),
    documentoId: uuid("documento_id"),
    descricao: text("descricao").notNull(),
    antes: jsonb("antes"),
    depois: jsonb("depois"),
  },
  (t) => [
    index("atividades_empresa_idx").on(t.empresaId),
    index("atividades_documento_idx").on(t.documentoId),
    index("atividades_criado_idx").on(t.criadoEm),
  ],
);

// ---------------------------------------------------------------- documentos
export const documentos = pgTable(
  "documentos",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    empresaId: uuid("empresa_id").references(() => empresas.id),
    tipo: text("tipo").notNull(),
    competencia: char("competencia", { length: 7 }), // AAAA-MM
    canalOrigem: canalOrigemEnum("canal_origem").notNull(),
    enviadoPor: text("enviado_por"),
    nomeOriginal: text("nome_original").notNull(),
    tamanho: bigint("tamanho", { mode: "number" }).notNull(),
    mime: text("mime"),
    sha256: char("sha256", { length: 64 }).notNull(),
    duplicadoDe: uuid("duplicado_de"),
    local: localArquivoEnum("local").notNull().default("quarentena"),
    nomeArquivoInterno: text("nome_arquivo_interno").notNull(),
    verificacao: verificacaoEnum("verificacao").notNull().default("pendente"),
    verificacaoDetalhe: text("verificacao_detalhe"),
    status: statusDocumentoEnum("status").notNull().default("recebido"),
    observacao: text("observacao"),
    criadoPor: uuid("criado_por")
      .notNull()
      .references(() => usuarios.id),
    criadoEm: criadoEm(),
    atualizadoEm: atualizadoEm(),
  },
  (t) => [
    index("documentos_empresa_idx").on(t.empresaId),
    index("documentos_sha_idx").on(t.sha256),
    index("documentos_status_idx").on(t.status),
  ],
);

// ---------------------------------------------------------------- obrigações
export const obrigacaoRegras = pgTable("obrigacao_regras", {
  id: uuid("id").primaryKey().defaultRandom(),
  nome: text("nome").notNull(),
  tipo: tipoObrigacaoEnum("tipo").notNull(),
  regimes: regimeEnum("regimes").array().notNull(),
  diaVencimento: integer("dia_vencimento").notNull(),
  mesesAposCompetencia: integer("meses_apos_competencia").notNull().default(1),
  ajusteDiaUtil: ajusteDiaUtilEnum("ajuste_dia_util").notNull().default("postergar"),
  vigenciaInicio: char("vigencia_inicio", { length: 7 }).notNull(),
  vigenciaFim: char("vigencia_fim", { length: 7 }),
  ativa: boolean("ativa").notNull().default(true),
  descricao: text("descricao"),
  criadoEm: criadoEm(),
  atualizadoEm: atualizadoEm(),
});

export const obrigacoes = pgTable(
  "obrigacoes",
  {
    id: uuid("id").primaryKey().defaultRandom(),
    empresaId: uuid("empresa_id")
      .notNull()
      .references(() => empresas.id),
    regraId: uuid("regra_id")
      .notNull()
      .references(() => obrigacaoRegras.id),
    competencia: char("competencia", { length: 7 }).notNull(),
    vencimento: date("vencimento").notNull(),
    responsavelId: uuid("responsavel_id").references(() => usuarios.id),
    status: statusObrigacaoEnum("status").notNull().default("pendente"),
    concluidaPor: uuid("concluida_por").references(() => usuarios.id),
    concluidaEm: timestamp("concluida_em", { withTimezone: true }),
    criadoEm: criadoEm(),
  },
  (t) => [
    uniqueIndex("obrigacoes_unica").on(t.empresaId, t.regraId, t.competencia),
    index("obrigacoes_vencimento_idx").on(t.vencimento),
  ],
);

