-- Histórico das simulações de CBS/IBS do Simples Nacional feitas com a calculadora oficial da Receita.
-- É uma SIMULAÇÃO: nada é lançado nem transmitido. O histórico é "só inserção", como o registro de atividades.
CREATE TABLE simulacoes_cbs_ibs (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  empresa_id uuid NOT NULL REFERENCES empresas(id),
  usuario_id uuid NOT NULL REFERENCES usuarios(id),
  usuario_nome text NOT NULL,
  criado_em timestamptz NOT NULL DEFAULT now(),
  data_fato_gerador date NOT NULL,
  tp_doc text NOT NULL,
  situacao text NOT NULL CHECK (situacao IN ('calculada','recusada')),
  http_status int NOT NULL,
  dados_enviados jsonb NOT NULL,
  resultado jsonb NOT NULL,
  total_cbs numeric(15,2),
  total_ibs numeric(15,2),
  versao_calculadora text,
  versao_banco_calculadora text
);
CREATE INDEX simulacoes_cbs_ibs_empresa_idx ON simulacoes_cbs_ibs(empresa_id, criado_em DESC);

CREATE OR REPLACE FUNCTION simulacoes_bloquear_alteracao() RETURNS trigger AS $$
BEGIN
  RAISE EXCEPTION 'O histórico de simulações não pode ser alterado nem apagado.';
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER simulacoes_somente_insercao
  BEFORE UPDATE OR DELETE ON simulacoes_cbs_ibs
  FOR EACH ROW EXECUTE FUNCTION simulacoes_bloquear_alteracao();
