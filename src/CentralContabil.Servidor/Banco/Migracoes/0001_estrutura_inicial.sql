-- Central Contábil — estrutura inicial (Etapa 1)
CREATE TABLE usuarios (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome text NOT NULL,
  email text NOT NULL UNIQUE,
  senha_hash text NOT NULL,
  perfil text NOT NULL DEFAULT 'colaborador' CHECK (perfil IN ('admin','colaborador')),
  ativo boolean NOT NULL DEFAULT true,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);

-- Guardamos só o hash do token de sessão; o token fica apenas no aplicativo.
CREATE TABLE sessoes (
  id char(64) PRIMARY KEY,
  usuario_id uuid NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
  expira_em timestamptz NOT NULL,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX sessoes_usuario_idx ON sessoes(usuario_id);

CREATE TABLE empresas (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  razao_social text NOT NULL,
  nome_fantasia text,
  cnpj char(14) NOT NULL UNIQUE,
  codigo_dominio text,
  situacao text NOT NULL DEFAULT 'ativa' CHECK (situacao IN ('ativa','paralisada','baixada')),
  observacoes text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE empresa_regimes (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  regime text NOT NULL CHECK (regime IN ('mei','simples_nacional','simples_hibrido','lucro_presumido','lucro_real')),
  inicio date NOT NULL,
  fim date,
  criado_em timestamptz NOT NULL DEFAULT now(),
  CHECK (fim IS NULL OR fim >= inicio)
);
CREATE INDEX empresa_regimes_empresa_idx ON empresa_regimes(empresa_id);

CREATE TABLE empresa_contatos (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  nome text NOT NULL,
  telefone text,
  email text,
  pode_enviar text,
  ativo boolean NOT NULL DEFAULT true,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX empresa_contatos_empresa_idx ON empresa_contatos(empresa_id);

-- Carteira (responsáveis internos) e acessos liberados.
CREATE TABLE empresa_acessos (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  usuario_id uuid NOT NULL REFERENCES usuarios(id),
  tipo text NOT NULL DEFAULT 'carteira' CHECK (tipo IN ('carteira','liberado')),
  area text NOT NULL DEFAULT 'geral' CHECK (area IN ('geral','fiscal','contabil','pessoal')),
  criado_em timestamptz NOT NULL DEFAULT now(),
  UNIQUE (empresa_id, usuario_id)
);
CREATE INDEX empresa_acessos_usuario_idx ON empresa_acessos(usuario_id);

CREATE TABLE atividades (
  id bigserial PRIMARY KEY,
  criado_em timestamptz NOT NULL DEFAULT now(),
  usuario_id uuid,
  usuario_nome text,
  acao text NOT NULL,
  entidade text NOT NULL,
  entidade_id text,
  empresa_id uuid,
  documento_id uuid,
  descricao text NOT NULL,
  antes jsonb,
  depois jsonb
);
CREATE INDEX atividades_empresa_idx ON atividades(empresa_id);
CREATE INDEX atividades_documento_idx ON atividades(documento_id);
CREATE INDEX atividades_criado_idx ON atividades(criado_em);

CREATE TABLE documentos (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid REFERENCES empresas(id),
  tipo text NOT NULL,
  competencia char(7),
  canal_origem text NOT NULL CHECK (canal_origem IN ('whatsapp','email','pessoalmente','correio','outro')),
  enviado_por text,
  nome_original text NOT NULL,
  tamanho bigint NOT NULL,
  mime text,
  sha256 char(64) NOT NULL,
  duplicado_de uuid,
  local text NOT NULL DEFAULT 'quarentena' CHECK (local IN ('quarentena','definitivo')),
  nome_arquivo_interno text NOT NULL,
  verificacao text NOT NULL DEFAULT 'pendente' CHECK (verificacao IN ('pendente','limpo','infectado','indisponivel','rejeitado')),
  verificacao_detalhe text,
  status text NOT NULL DEFAULT 'recebido' CHECK (status IN ('recebido','aguardando_identificacao','identificado','vinculado',
    'aguardando_conferencia','processado','com_problema','pendente_resolucao')),
  observacao text,
  criado_por uuid NOT NULL REFERENCES usuarios(id),
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX documentos_empresa_idx ON documentos(empresa_id);
CREATE INDEX documentos_sha_idx ON documentos(sha256);
CREATE INDEX documentos_status_idx ON documentos(status);

CREATE TABLE obrigacao_regras (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome text NOT NULL,
  tipo text NOT NULL CHECK (tipo IN ('fiscal','contabil','trabalhista')),
  regimes text[] NOT NULL,
  dia_vencimento int NOT NULL CHECK (dia_vencimento BETWEEN 1 AND 31),
  meses_apos_competencia int NOT NULL DEFAULT 1 CHECK (meses_apos_competencia BETWEEN 0 AND 12),
  ajuste_dia_util text NOT NULL DEFAULT 'postergar' CHECK (ajuste_dia_util IN ('antecipar','postergar','manter')),
  vigencia_inicio char(7) NOT NULL,
  vigencia_fim char(7),
  ativa boolean NOT NULL DEFAULT true,
  descricao text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE obrigacoes (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  regra_id uuid NOT NULL REFERENCES obrigacao_regras(id),
  competencia char(7) NOT NULL,
  vencimento date NOT NULL,
  responsavel_id uuid REFERENCES usuarios(id),
  status text NOT NULL DEFAULT 'pendente' CHECK (status IN ('pendente','concluida')),
  concluida_por uuid REFERENCES usuarios(id),
  concluida_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  UNIQUE (empresa_id, regra_id, competencia)
);
CREATE INDEX obrigacoes_vencimento_idx ON obrigacoes(vencimento);
