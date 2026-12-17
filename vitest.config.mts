import { defineConfig } from "vitest/config";
import path from "node:path";

export default defineConfig({
  resolve: { alias: { "@": path.resolve(import.meta.dirname, "src") } },
  test: {
    include: ["testes/**/*.test.ts"],
    // Os testes com banco usam o mesmo banco de teste; rodam um arquivo por vez.
    fileParallelism: false,
    testTimeout: 30000,
    hookTimeout: 60000,
    env: loadEnvFile(),
  },
});

function loadEnvFile(): Record<string, string> {
  try {
    process.loadEnvFile(".env");
  } catch {
    /* sem .env: os testes com banco serão pulados com aviso */
  }
  return {};
}
