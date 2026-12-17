import { getTableName, sql, type SQL } from "drizzle-orm";
import type { AnyPgColumn } from "drizzle-orm/pg-core";

/**
 * Referência SEMPRE qualificada ("tabela"."coluna") para usar dentro de subconsultas.
 * Sem isso, o Drizzle escreve só "id" em consultas de uma tabela, e dentro de uma
 * subconsulta o Postgres poderia ligar o nome à tabela errada.
 */
export function ref(coluna: AnyPgColumn): SQL {
  return sql.raw(`"${getTableName(coluna.table)}"."${coluna.name}"`);
}
