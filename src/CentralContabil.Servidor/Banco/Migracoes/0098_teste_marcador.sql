-- SÓ NA BRANCH DE TESTE verificar-item3 (nunca vai para a etapa-1).
-- Esta migração DÁ CERTO e muda o banco (cria uma tabela marcadora); a 0099 falha logo depois.
-- Prova que o atualizar-do-github.bat volta o banco para a cópia de antes (a marcadora tem de sumir).
CREATE TABLE teste_volta_banco_marcador (criada_em timestamptz NOT NULL DEFAULT now());
INSERT INTO teste_volta_banco_marcador DEFAULT VALUES;
