CREATE TYPE "public"."ajuste_dia_util" AS ENUM('antecipar', 'postergar', 'manter');--> statement-breakpoint
CREATE TYPE "public"."area" AS ENUM('geral', 'fiscal', 'contabil', 'pessoal');--> statement-breakpoint
CREATE TYPE "public"."canal_origem" AS ENUM('whatsapp', 'email', 'pessoalmente', 'correio', 'outro');--> statement-breakpoint
CREATE TYPE "public"."local_arquivo" AS ENUM('quarentena', 'definitivo');--> statement-breakpoint
CREATE TYPE "public"."perfil" AS ENUM('admin', 'colaborador');--> statement-breakpoint
CREATE TYPE "public"."regime" AS ENUM('mei', 'simples_nacional', 'simples_hibrido', 'lucro_presumido', 'lucro_real');--> statement-breakpoint
CREATE TYPE "public"."situacao_empresa" AS ENUM('ativa', 'paralisada', 'baixada');--> statement-breakpoint
CREATE TYPE "public"."status_documento" AS ENUM('recebido', 'aguardando_identificacao', 'identificado', 'vinculado', 'aguardando_conferencia', 'processado', 'com_problema', 'pendente_resolucao');--> statement-breakpoint
CREATE TYPE "public"."status_obrigacao" AS ENUM('pendente', 'concluida');--> statement-breakpoint
CREATE TYPE "public"."tipo_acesso" AS ENUM('carteira', 'liberado');--> statement-breakpoint
CREATE TYPE "public"."tipo_obrigacao" AS ENUM('fiscal', 'contabil', 'trabalhista');--> statement-breakpoint
CREATE TYPE "public"."verificacao_arquivo" AS ENUM('pendente', 'limpo', 'infectado', 'indisponivel', 'rejeitado');--> statement-breakpoint
CREATE TABLE "atividades" (
	"id" bigserial PRIMARY KEY NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL,
	"usuario_id" uuid,
	"usuario_nome" text,
	"acao" text NOT NULL,
	"entidade" text NOT NULL,
	"entidade_id" text,
	"empresa_id" uuid,
	"documento_id" uuid,
	"descricao" text NOT NULL,
	"antes" jsonb,
	"depois" jsonb
);
--> statement-breakpoint
CREATE TABLE "documentos" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"empresa_id" uuid,
	"tipo" text NOT NULL,
	"competencia" char(7),
	"canal_origem" "canal_origem" NOT NULL,
	"enviado_por" text,
	"nome_original" text NOT NULL,
	"tamanho" bigint NOT NULL,
	"mime" text,
	"sha256" char(64) NOT NULL,
	"duplicado_de" uuid,
	"local" "local_arquivo" DEFAULT 'quarentena' NOT NULL,
	"nome_arquivo_interno" text NOT NULL,
	"verificacao" "verificacao_arquivo" DEFAULT 'pendente' NOT NULL,
	"verificacao_detalhe" text,
	"status" "status_documento" DEFAULT 'recebido' NOT NULL,
	"observacao" text,
	"criado_por" uuid NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL,
	"atualizado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "empresa_acessos" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"empresa_id" uuid NOT NULL,
	"usuario_id" uuid NOT NULL,
	"tipo" "tipo_acesso" DEFAULT 'carteira' NOT NULL,
	"area" "area" DEFAULT 'geral' NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "empresa_contatos" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"empresa_id" uuid NOT NULL,
	"nome" text NOT NULL,
	"telefone" text,
	"email" text,
	"pode_enviar" text,
	"ativo" boolean DEFAULT true NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "empresa_regimes" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"empresa_id" uuid NOT NULL,
	"regime" "regime" NOT NULL,
	"inicio" date NOT NULL,
	"fim" date,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "empresas" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"razao_social" text NOT NULL,
	"nome_fantasia" text,
	"cnpj" char(14) NOT NULL,
	"codigo_dominio" text,
	"situacao" "situacao_empresa" DEFAULT 'ativa' NOT NULL,
	"observacoes" text,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL,
	"atualizado_em" timestamp with time zone DEFAULT now() NOT NULL,
	CONSTRAINT "empresas_cnpj_unique" UNIQUE("cnpj")
);
--> statement-breakpoint
CREATE TABLE "obrigacao_regras" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"nome" text NOT NULL,
	"tipo" "tipo_obrigacao" NOT NULL,
	"regimes" "regime"[] NOT NULL,
	"dia_vencimento" integer NOT NULL,
	"meses_apos_competencia" integer DEFAULT 1 NOT NULL,
	"ajuste_dia_util" "ajuste_dia_util" DEFAULT 'postergar' NOT NULL,
	"vigencia_inicio" char(7) NOT NULL,
	"vigencia_fim" char(7),
	"ativa" boolean DEFAULT true NOT NULL,
	"descricao" text,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL,
	"atualizado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "obrigacoes" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"empresa_id" uuid NOT NULL,
	"regra_id" uuid NOT NULL,
	"competencia" char(7) NOT NULL,
	"vencimento" date NOT NULL,
	"responsavel_id" uuid,
	"status" "status_obrigacao" DEFAULT 'pendente' NOT NULL,
	"concluida_por" uuid,
	"concluida_em" timestamp with time zone,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "sessoes" (
	"id" char(64) PRIMARY KEY NOT NULL,
	"usuario_id" uuid NOT NULL,
	"expira_em" timestamp with time zone NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL
);
--> statement-breakpoint
CREATE TABLE "usuarios" (
	"id" uuid PRIMARY KEY DEFAULT gen_random_uuid() NOT NULL,
	"nome" text NOT NULL,
	"email" text NOT NULL,
	"senha_hash" text NOT NULL,
	"perfil" "perfil" DEFAULT 'colaborador' NOT NULL,
	"ativo" boolean DEFAULT true NOT NULL,
	"criado_em" timestamp with time zone DEFAULT now() NOT NULL,
	"atualizado_em" timestamp with time zone DEFAULT now() NOT NULL,
	CONSTRAINT "usuarios_email_unique" UNIQUE("email")
);
--> statement-breakpoint
ALTER TABLE "documentos" ADD CONSTRAINT "documentos_empresa_id_empresas_id_fk" FOREIGN KEY ("empresa_id") REFERENCES "public"."empresas"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "documentos" ADD CONSTRAINT "documentos_criado_por_usuarios_id_fk" FOREIGN KEY ("criado_por") REFERENCES "public"."usuarios"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "empresa_acessos" ADD CONSTRAINT "empresa_acessos_empresa_id_empresas_id_fk" FOREIGN KEY ("empresa_id") REFERENCES "public"."empresas"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "empresa_acessos" ADD CONSTRAINT "empresa_acessos_usuario_id_usuarios_id_fk" FOREIGN KEY ("usuario_id") REFERENCES "public"."usuarios"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "empresa_contatos" ADD CONSTRAINT "empresa_contatos_empresa_id_empresas_id_fk" FOREIGN KEY ("empresa_id") REFERENCES "public"."empresas"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "empresa_regimes" ADD CONSTRAINT "empresa_regimes_empresa_id_empresas_id_fk" FOREIGN KEY ("empresa_id") REFERENCES "public"."empresas"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "obrigacoes" ADD CONSTRAINT "obrigacoes_empresa_id_empresas_id_fk" FOREIGN KEY ("empresa_id") REFERENCES "public"."empresas"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "obrigacoes" ADD CONSTRAINT "obrigacoes_regra_id_obrigacao_regras_id_fk" FOREIGN KEY ("regra_id") REFERENCES "public"."obrigacao_regras"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "obrigacoes" ADD CONSTRAINT "obrigacoes_responsavel_id_usuarios_id_fk" FOREIGN KEY ("responsavel_id") REFERENCES "public"."usuarios"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "obrigacoes" ADD CONSTRAINT "obrigacoes_concluida_por_usuarios_id_fk" FOREIGN KEY ("concluida_por") REFERENCES "public"."usuarios"("id") ON DELETE no action ON UPDATE no action;--> statement-breakpoint
ALTER TABLE "sessoes" ADD CONSTRAINT "sessoes_usuario_id_usuarios_id_fk" FOREIGN KEY ("usuario_id") REFERENCES "public"."usuarios"("id") ON DELETE cascade ON UPDATE no action;--> statement-breakpoint
CREATE INDEX "atividades_empresa_idx" ON "atividades" USING btree ("empresa_id");--> statement-breakpoint
CREATE INDEX "atividades_documento_idx" ON "atividades" USING btree ("documento_id");--> statement-breakpoint
CREATE INDEX "atividades_criado_idx" ON "atividades" USING btree ("criado_em");--> statement-breakpoint
CREATE INDEX "documentos_empresa_idx" ON "documentos" USING btree ("empresa_id");--> statement-breakpoint
CREATE INDEX "documentos_sha_idx" ON "documentos" USING btree ("sha256");--> statement-breakpoint
CREATE INDEX "documentos_status_idx" ON "documentos" USING btree ("status");--> statement-breakpoint
CREATE UNIQUE INDEX "empresa_acessos_unico" ON "empresa_acessos" USING btree ("empresa_id","usuario_id");--> statement-breakpoint
CREATE INDEX "empresa_acessos_usuario_idx" ON "empresa_acessos" USING btree ("usuario_id");--> statement-breakpoint
CREATE INDEX "empresa_contatos_empresa_idx" ON "empresa_contatos" USING btree ("empresa_id");--> statement-breakpoint
CREATE INDEX "empresa_regimes_empresa_idx" ON "empresa_regimes" USING btree ("empresa_id");--> statement-breakpoint
CREATE UNIQUE INDEX "obrigacoes_unica" ON "obrigacoes" USING btree ("empresa_id","regra_id","competencia");--> statement-breakpoint
CREATE INDEX "obrigacoes_vencimento_idx" ON "obrigacoes" USING btree ("vencimento");--> statement-breakpoint
CREATE INDEX "sessoes_usuario_idx" ON "sessoes" USING btree ("usuario_id");