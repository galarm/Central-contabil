-- Alíquotas efetivas de CBS e IBS de cada empresa do Simples, por competência (AAAA-MM), como a calculadora da Receita
-- pede: por anexo (I a V) e, nos anexos III a V, o par "sem redistribuição do ISS". Preenchem a simulação automaticamente.
CREATE TABLE aliquotas_efetivas (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  competencia char(7) NOT NULL CHECK (competencia ~ '^\d{4}-(0[1-9]|1[0-2])$'),
  fator_r boolean NOT NULL DEFAULT false,
  impedimento_sublimite boolean NOT NULL DEFAULT false,
  atualizado_por uuid REFERENCES usuarios(id),
  atualizado_por_nome text NOT NULL,
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  UNIQUE (empresa_id, competencia)
);

CREATE TABLE aliquotas_efetivas_anexos (
  aliquotas_id uuid NOT NULL REFERENCES aliquotas_efetivas(id) ON DELETE CASCADE,
  anexo text NOT NULL CHECK (anexo IN ('anexoI','anexoII','anexoIII','anexoIV','anexoV')),
  p_cbs numeric(7,4) CHECK (p_cbs BETWEEN 0 AND 100),
  p_ibs numeric(7,4) CHECK (p_ibs BETWEEN 0 AND 100),
  p_cbs_sem_iss numeric(7,4) CHECK (p_cbs_sem_iss BETWEEN 0 AND 100),
  p_ibs_sem_iss numeric(7,4) CHECK (p_ibs_sem_iss BETWEEN 0 AND 100),
  PRIMARY KEY (aliquotas_id, anexo),
  CHECK (anexo IN ('anexoIII','anexoIV','anexoV') OR (p_cbs_sem_iss IS NULL AND p_ibs_sem_iss IS NULL))
);
