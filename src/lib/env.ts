import { z } from "zod";

/**
 * Lê e valida as variáveis de ambiente (.env) uma única vez.
 * Se algo estiver faltando, o app para com uma mensagem clara —
 * mas sem nunca mostrar o valor de senhas.
 */
const esquema = z.object({
  DATABASE_URL: z.string().min(1, "DATABASE_URL não foi preenchida no .env"),
  ARMAZENAMENTO_DIR: z.string().default("./armazenamento"),
  MAX_UPLOAD_MB: z.coerce.number().int().positive().max(200).default(25),
  ANTIVIRUS: z.enum(["defender", "teste-eicar"]).default("defender"),
  DEFENDER_CAMINHO: z.string().optional(),
  COOKIE_SEGURO: z
    .enum(["true", "false"])
    .default("true")
    .transform((v) => v === "true"),
  FUSO_HORARIO: z.string().default("America/Sao_Paulo"),
  NODE_ENV: z.string().default("development"),
});

export type Env = z.infer<typeof esquema>;

let cache: Env | null = null;

export function env(): Env {
  if (cache) return cache;
  const resultado = esquema.safeParse(process.env);
  if (!resultado.success) {
    const problemas = resultado.error.issues
      .map((i) => `- ${i.path.join(".")}: ${i.message}`)
      .join("\n");
    throw new Error(`Configuração inválida no .env:\n${problemas}`);
  }
  if (resultado.data.ANTIVIRUS === "teste-eicar" && resultado.data.NODE_ENV === "production") {
    throw new Error(
      'ANTIVIRUS=teste-eicar é só para testes e não pode ser usado em produção. Use ANTIVIRUS=defender.',
    );
  }
  cache = resultado.data;
  return cache;
}
