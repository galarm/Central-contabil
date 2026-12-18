-- SÓ NA BRANCH DE TESTE verificar-item3 (nunca vai para a etapa-1).
-- Passa no banco de TESTE e falha no banco do escritório, para provar que o atualizar-do-github.bat
-- volta para a versão anterior quando a atualização do banco falha. Não altera nada: só gera o erro.
DO $$
BEGIN
  IF current_database() NOT ILIKE '%test%' THEN
    RAISE EXCEPTION 'Falha proposital: testando a volta para a versão anterior';
  END IF;
END $$;
