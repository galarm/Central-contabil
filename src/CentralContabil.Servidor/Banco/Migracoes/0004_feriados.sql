-- Feriados considerados no cálculo dos vencimentos (sábado, domingo e feriado não são dias úteis).
-- Nacionais valem para todos; estaduais e municipais são os do escritório (ex.: MT / Cuiabá), cadastrados pelo administrador.
CREATE TABLE feriados (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  data date NOT NULL,
  nome text NOT NULL CHECK (length(btrim(nome)) BETWEEN 2 AND 120),
  abrangencia text NOT NULL CHECK (abrangencia IN ('nacional','estadual','municipal')),
  uf char(2),
  municipio text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  CHECK (
    (abrangencia = 'nacional'  AND uf IS NULL     AND municipio IS NULL) OR
    (abrangencia = 'estadual'  AND uf IS NOT NULL AND municipio IS NULL) OR
    (abrangencia = 'municipal' AND uf IS NOT NULL AND municipio IS NOT NULL)
  )
);
CREATE UNIQUE INDEX feriados_unico ON feriados (data, abrangencia, coalesce(uf, ''), lower(coalesce(municipio, '')));
CREATE INDEX feriados_data_idx ON feriados (data);

-- Feriados nacionais de 2027 (Lei 662/1949, Lei 6.802/1980, Lei 9.093/1995 e Lei 14.759/2023, como na
-- portaria anual do governo federal). Carnaval e Corpus Christi são ponto facultativo, não feriado: não entram.
INSERT INTO feriados (data, nome, abrangencia) VALUES
  ('2027-01-01', 'Confraternização Universal', 'nacional'),
  ('2027-03-26', 'Paixão de Cristo', 'nacional'),
  ('2027-04-21', 'Tiradentes', 'nacional'),
  ('2027-05-01', 'Dia do Trabalho', 'nacional'),
  ('2027-09-07', 'Independência do Brasil', 'nacional'),
  ('2027-10-12', 'Nossa Senhora Aparecida', 'nacional'),
  ('2027-11-02', 'Finados', 'nacional'),
  ('2027-11-15', 'Proclamação da República', 'nacional'),
  ('2027-11-20', 'Dia Nacional de Zumbi e da Consciência Negra', 'nacional'),
  ('2027-12-25', 'Natal', 'nacional');
