import { describe, expect, it } from "vitest";
import { proximosStatus, podeMudarStatus } from "@/modulos/documentos/status";
import { regimeNaCompetencia, validarNovoPeriodo, type PeriodoRegime } from "@/modulos/empresas/regimes";
import { calcularVencimento, regraValidaNaCompetencia, situacaoObrigacao } from "@/modulos/obrigacoes/vencimento";
import { limparParaAuditoria, diferenca } from "@/modulos/auditoria/registrar";

const historico: PeriodoRegime[] = [
  { regime: "simples_nacional", inicio: "2020-01-01", fim: "2025-12-31" },
  { regime: "lucro_presumido", inicio: "2026-01-01", fim: null },
];

describe("Histórico de regime", () => {
  it("encontra o regime vigente na competência", () => {
    expect(regimeNaCompetencia(historico, "2025-12")).toBe("simples_nacional");
    expect(regimeNaCompetencia(historico, "2026-01")).toBe("lucro_presumido");
    expect(regimeNaCompetencia(historico, "2019-12")).toBeNull();
  });
  it("troca no meio do mês: vale o regime do último dia", () => {
    const h: PeriodoRegime[] = [
      { regime: "mei", inicio: "2024-01-01", fim: "2026-03-14" },
      { regime: "simples_nacional", inicio: "2026-03-15", fim: null },
    ];
    expect(regimeNaCompetencia(h, "2026-03")).toBe("simples_nacional");
  });
  it("não deixa períodos se sobreporem", () => {
    expect(validarNovoPeriodo(historico, { regime: "lucro_real", inicio: "2026-06-01", fim: null })).toMatch(/sobrepõe/);
    expect(validarNovoPeriodo(historico.slice(0, 1), { regime: "lucro_real", inicio: "2026-01-01", fim: null })).toBeNull();
    expect(validarNovoPeriodo([], { regime: "mei", inicio: "2026-02-01", fim: "2026-01-01" })).toMatch(/anterior/);
  });
});

describe("Ciclo de vida do documento", () => {
  const limpo = { status: "aguardando_identificacao" as const, empresaId: null, verificacao: "limpo" as const };
  it("sem empresa não pode ir para vinculado/conferência", () => {
    expect(podeMudarStatus(limpo, "vinculado")).toMatch(/Vincule/);
    expect(proximosStatus(limpo)).not.toContain("vinculado");
    expect(proximosStatus(limpo)).toContain("com_problema");
  });
  it("arquivo bloqueado não anda no fluxo", () => {
    const bloqueado = { status: "com_problema" as const, empresaId: "x", verificacao: "infectado" as const };
    expect(proximosStatus(bloqueado)).toEqual([]);
    expect(podeMudarStatus(bloqueado, "vinculado")).toMatch(/não foi liberado/);
  });
  it("segue o fluxo vinculado → conferência → processado e recusa saltos", () => {
    const doc = { status: "vinculado" as const, empresaId: "x", verificacao: "limpo" as const };
    expect(podeMudarStatus(doc, "aguardando_conferencia")).toBeNull();
    expect(podeMudarStatus(doc, "processado")).toMatch(/Não é possível/);
    expect(podeMudarStatus({ ...doc, status: "aguardando_conferencia" }, "processado")).toBeNull();
  });
});

describe("Vencimentos", () => {
  const regra = { diaVencimento: 20, mesesAposCompetencia: 1, ajusteDiaUtil: "postergar" as const };
  it("dia 20 do mês seguinte, em dia útil", () => {
    expect(calcularVencimento("2026-10", regra)).toBe("2026-11-20"); // sexta-feira
  });
  it("posterga sábado/domingo para segunda", () => {
    expect(calcularVencimento("2026-08", regra)).toBe("2026-09-21"); // 20/09/2026 é domingo
  });
  it("antecipa quando a regra manda", () => {
    expect(calcularVencimento("2026-08", { ...regra, ajusteDiaUtil: "antecipar" })).toBe("2026-09-18");
  });
  it("vira de ano e usa o último dia quando o mês é curto", () => {
    expect(calcularVencimento("2026-12", { ...regra, ajusteDiaUtil: "manter" })).toBe("2027-01-20");
    expect(calcularVencimento("2027-01", { diaVencimento: 31, mesesAposCompetencia: 1, ajusteDiaUtil: "manter" })).toBe("2027-02-28");
  });
  it("respeita o período de validade da regra", () => {
    const r = { vigenciaInicio: "2026-01", vigenciaFim: "2026-06", ativa: true };
    expect(regraValidaNaCompetencia(r, "2025-12")).toBe(false);
    expect(regraValidaNaCompetencia(r, "2026-03")).toBe(true);
    expect(regraValidaNaCompetencia(r, "2026-07")).toBe(false);
    expect(regraValidaNaCompetencia({ ...r, ativa: false }, "2026-03")).toBe(false);
  });
  it("classifica atrasada / vence em breve / em dia", () => {
    expect(situacaoObrigacao({ status: "pendente", vencimento: "2026-12-10" }, "2026-12-17")).toBe("atrasada");
    expect(situacaoObrigacao({ status: "pendente", vencimento: "2026-12-20" }, "2026-12-17")).toBe("vence_em_breve");
    expect(situacaoObrigacao({ status: "pendente", vencimento: "2027-01-20" }, "2026-12-17")).toBe("em_dia");
    expect(situacaoObrigacao({ status: "concluida", vencimento: "2026-12-10" }, "2026-12-17")).toBe("concluida");
  });
});

describe("Auditoria", () => {
  it("nunca guarda senhas, hashes ou tokens", () => {
    const limpo = limparParaAuditoria({ nome: "Ana", senhaHash: "x", token: "y", senha: "z" });
    expect(limpo).toEqual({ nome: "Ana" });
  });
  it("guarda só o que mudou", () => {
    const d = diferenca({ nome: "A", cnpj: "1" }, { nome: "B", cnpj: "1" });
    expect(d).toEqual({ antes: { nome: "A" }, depois: { nome: "B" }, mudou: true });
  });
});
