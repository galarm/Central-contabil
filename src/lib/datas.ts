/** Datas sempre no fuso do escritório (FUSO_HORARIO no .env). */

function fuso(): string {
  return process.env.FUSO_HORARIO || "America/Sao_Paulo";
}

/** Data de hoje no formato AAAA-MM-DD. */
export function hojeISO(agora = new Date()): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: fuso(), year: "numeric", month: "2-digit", day: "2-digit" }).format(agora);
}

export function competenciaAtual(agora = new Date()): string {
  return hojeISO(agora).slice(0, 7);
}

/** Competência anterior (AAAA-MM). */
export function competenciaAnterior(c: string): string {
  const [a, m] = c.split("-").map(Number);
  return m === 1 ? `${a - 1}-12` : `${a}-${String(m - 1).padStart(2, "0")}`;
}

/** AAAA-MM-DD → DD/MM/AAAA */
export function formatarData(iso: string | null | undefined): string {
  if (!iso) return "—";
  const [a, m, d] = iso.slice(0, 10).split("-");
  return `${d}/${m}/${a}`;
}

/** AAAA-MM → MM/AAAA */
export function formatarCompetencia(c: string | null | undefined): string {
  if (!c) return "—";
  return `${c.slice(5, 7)}/${c.slice(0, 4)}`;
}

export function formatarDataHora(d: Date | string | null | undefined): string {
  if (!d) return "—";
  return new Intl.DateTimeFormat("pt-BR", {
    timeZone: fuso(),
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(d));
}

/** Soma dias a uma data AAAA-MM-DD. */
export function somarDias(iso: string, dias: number): string {
  const d = new Date(iso + "T00:00:00Z");
  d.setUTCDate(d.getUTCDate() + dias);
  return d.toISOString().slice(0, 10);
}
