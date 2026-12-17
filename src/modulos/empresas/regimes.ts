/** Regras do histórico de regime tributário (funções puras, testadas). */

export const REGIMES = {
  mei: "MEI",
  simples_nacional: "Simples Nacional",
  simples_hibrido: "Simples Híbrido",
  lucro_presumido: "Lucro Presumido",
  lucro_real: "Lucro Real",
} as const;

export type Regime = keyof typeof REGIMES;

export type PeriodoRegime = {
  regime: Regime;
  inicio: string; // AAAA-MM-DD
  fim: string | null; // AAAA-MM-DD ou null (em vigor)
};

/** Regime vigente numa data (AAAA-MM-DD). */
export function regimeNaData(historico: PeriodoRegime[], data: string): Regime | null {
  const p = historico.find((h) => h.inicio <= data && (h.fim === null || h.fim >= data));
  return p ? p.regime : null;
}

/** Último dia de uma competência AAAA-MM. */
export function ultimoDiaCompetencia(competencia: string): string {
  const [a, m] = competencia.split("-").map(Number);
  const d = new Date(Date.UTC(a, m, 0));
  return d.toISOString().slice(0, 10);
}

/**
 * Regime vigente numa competência: o regime em vigor no ÚLTIMO dia do mês.
 * (Se a empresa trocou de regime no meio do mês, vale o novo.)
 */
export function regimeNaCompetencia(historico: PeriodoRegime[], competencia: string): Regime | null {
  return regimeNaData(historico, ultimoDiaCompetencia(competencia));
}

/**
 * Verifica se um novo período pode entrar no histórico sem sobrepor outro.
 * Devolve uma mensagem de erro ou null se estiver tudo certo.
 */
export function validarNovoPeriodo(historico: PeriodoRegime[], novo: PeriodoRegime): string | null {
  if (novo.fim !== null && novo.fim < novo.inicio) return "A data de fim não pode ser anterior à de início.";
  const fimNovo = novo.fim ?? "9999-12-31";
  for (const h of historico) {
    const fimH = h.fim ?? "9999-12-31";
    if (novo.inicio <= fimH && h.inicio <= fimNovo) {
      return `O período se sobrepõe ao regime ${REGIMES[h.regime]} (${h.inicio} até ${h.fim ?? "hoje"}). Encerre o período anterior primeiro.`;
    }
  }
  return null;
}
