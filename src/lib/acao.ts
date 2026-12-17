/** Utilitário das "server actions": transforma erros em mensagens para a tela. */
import "server-only";
import { revalidatePath } from "next/cache";
import { unstable_rethrow } from "next/navigation";
import { mensagemDeErro } from "./erros";

export type EstadoAcao = { erro?: string; ok?: string; dados?: unknown } | null;

export async function executarAcao(fn: () => Promise<string | void | EstadoAcao>): Promise<EstadoAcao> {
  try {
    const r = await fn();
    revalidatePath("/", "layout");
    if (typeof r === "string") return { ok: r };
    return r ?? { ok: "Salvo." };
  } catch (e) {
    unstable_rethrow(e); // deixa passar redirecionamentos do Next
    return { erro: mensagemDeErro(e) };
  }
}

export function texto(fd: FormData, campo: string): string {
  const v = fd.get(campo);
  return typeof v === "string" ? v : "";
}
