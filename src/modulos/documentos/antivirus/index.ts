import { env } from "@/lib/env";
import { DefenderAntivirus, localizarMpCmdRun } from "./defender";
import { TesteEicarAntivirus } from "./teste-eicar";
import type { Antivirus } from "./tipos";

export type { Antivirus, ResultadoVerificacao } from "./tipos";

let substituto: Antivirus | null = null;

/** Usado pelos testes automáticos para injetar um antivírus simulado. */
export function definirAntivirus(a: Antivirus | null) {
  substituto = a;
}

export function obterAntivirus(): Antivirus {
  if (substituto) return substituto;
  const e = env();
  if (e.ANTIVIRUS === "teste-eicar") return new TesteEicarAntivirus();
  return new DefenderAntivirus(localizarMpCmdRun(e.DEFENDER_CAMINHO || undefined));
}
