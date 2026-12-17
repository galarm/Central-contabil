/** Cálculo de vencimentos e validade das regras (funções puras, testadas). */

export type AjusteDiaUtil = "antecipar" | "postergar" | "manter";

export type RegraVencimento = {
  diaVencimento: number; // 1..31 (se o mês não tiver o dia, usa o último dia)
  mesesAposCompetencia: number; // 0 = no mesmo mês, 1 = mês seguinte…
  ajusteDiaUtil: AjusteDiaUtil;
};

function paraTexto(d: Date) {
  return d.toISOString().slice(0, 10);
}

/**
 * Vencimento de uma competência (AAAA-MM) → data AAAA-MM-DD.
 * ATENÇÃO: considera só sábados e domingos. Feriados ainda não entram.
 */
export function calcularVencimento(competencia: string, regra: RegraVencimento): string {
  const [ano, mes] = competencia.split("-").map(Number);
  const mesAlvo = mes - 1 + regra.mesesAposCompetencia; // base 0
  const ultimoDia = new Date(Date.UTC(ano, mesAlvo + 1, 0)).getUTCDate();
  const dia = Math.min(regra.diaVencimento, ultimoDia);
  const data = new Date(Date.UTC(ano, mesAlvo, dia));

  if (regra.ajusteDiaUtil !== "manter") {
    const passo = regra.ajusteDiaUtil === "antecipar" ? -1 : 1;
    while (data.getUTCDay() === 0 || data.getUTCDay() === 6) data.setUTCDate(data.getUTCDate() + passo);
  }
  return paraTexto(data);
}

/** A regra vale para a competência? (vigência em competências AAAA-MM) */
export function regraValidaNaCompetencia(
  regra: { vigenciaInicio: string; vigenciaFim: string | null; ativa: boolean },
  competencia: string,
): boolean {
  if (!regra.ativa) return false;
  if (competencia < regra.vigenciaInicio) return false;
  if (regra.vigenciaFim !== null && competencia > regra.vigenciaFim) return false;
  return true;
}

export function competenciaValida(c: string): boolean {
  if (!/^\d{4}-\d{2}$/.test(c)) return false;
  const m = Number(c.slice(5));
  return m >= 1 && m <= 12;
}

/** Situação de uma obrigação para destaque na tela. */
export function situacaoObrigacao(
  o: { status: "pendente" | "concluida"; vencimento: string },
  hoje: string,
  diasAlerta = 7,
): "concluida" | "atrasada" | "vence_em_breve" | "em_dia" {
  if (o.status === "concluida") return "concluida";
  if (o.vencimento < hoje) return "atrasada";
  const limite = new Date(hoje + "T00:00:00Z");
  limite.setUTCDate(limite.getUTCDate() + diasAlerta);
  if (o.vencimento <= paraTexto(limite)) return "vence_em_breve";
  return "em_dia";
}

/** Área interna responsável por cada tipo de obrigação (para escolher o responsável). */
export function areaDoTipo(tipo: "fiscal" | "contabil" | "trabalhista"): "fiscal" | "contabil" | "pessoal" {
  return tipo === "trabalhista" ? "pessoal" : tipo;
}
