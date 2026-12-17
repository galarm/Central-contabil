import { defineConfig } from "drizzle-kit";

// Usado só pelo "npm run db:gerar" (gera os arquivos SQL de migração a partir do esquema).
export default defineConfig({
  dialect: "postgresql",
  schema: "./src/db/esquema.ts",
  out: "./drizzle",
});
