-- O registro de atividades é "só inserção": ninguém altera nem apaga, nem o próprio app.
CREATE OR REPLACE FUNCTION atividades_bloquear_alteracao() RETURNS trigger AS $$
BEGIN
  RAISE EXCEPTION 'O registro de atividades não pode ser alterado nem apagado.';
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER atividades_somente_insercao
  BEFORE UPDATE OR DELETE ON atividades
  FOR EACH ROW EXECUTE FUNCTION atividades_bloquear_alteracao();

CREATE TRIGGER atividades_sem_truncate
  BEFORE TRUNCATE ON atividades
  FOR EACH STATEMENT EXECUTE FUNCTION atividades_bloquear_alteracao();
