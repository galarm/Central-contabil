import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { REGIMES } from "@/modulos/empresas/regimes";
import { AJUSTES, TIPOS_OBRIGACAO } from "@/modulos/obrigacoes/servico";
import type { obrigacaoRegras } from "@/db/esquema";
import { salvarRegraAcao } from "../acoes";

export function FormRegra({ r }: { r?: typeof obrigacaoRegras.$inferSelect }) {
  return (
    <Formulario acao={salvarRegraAcao}>
      <input type="hidden" name="id" value={r?.id ?? ""} />
      <div className="campos">
        <label style={{ gridColumn: "span 2" }}>Nome *<input name="nome" required defaultValue={r?.nome} placeholder="ex.: DAS" /></label>
        <label>
          Tipo *
          <select name="tipo" defaultValue={r?.tipo ?? "fiscal"}>{Object.entries(TIPOS_OBRIGACAO).map(([k, t]) => <option key={k} value={k}>{t}</option>)}</select>
        </label>
      </div>
      <fieldset style={{ border: "1px solid var(--borda)", borderRadius: 6 }}>
        <legend>Regimes a que se aplica *</legend>
        <div className="acoes">
          {Object.entries(REGIMES).map(([k, t]) => (
            <label key={k} className="linha"><input type="checkbox" name="regimes" value={k} defaultChecked={r?.regimes.includes(k as never)} /> {t}</label>
          ))}
        </div>
      </fieldset>
      <div className="campos">
        <label>Dia do vencimento *<input type="number" name="diaVencimento" min={1} max={31} required defaultValue={r?.diaVencimento ?? 20} /></label>
        <label>
          Meses após a competência *
          <select name="mesesAposCompetencia" defaultValue={String(r?.mesesAposCompetencia ?? 1)}>
            <option value="0">0 — no próprio mês</option>
            <option value="1">1 — mês seguinte</option>
            <option value="2">2 meses depois</option>
            <option value="3">3 meses depois</option>
          </select>
        </label>
        <label>
          Fim de semana
          <select name="ajusteDiaUtil" defaultValue={r?.ajusteDiaUtil ?? "postergar"}>{Object.entries(AJUSTES).map(([k, t]) => <option key={k} value={k}>{t}</option>)}</select>
        </label>
        <label>Vale a partir da competência *<input type="month" name="vigenciaInicio" required defaultValue={r?.vigenciaInicio ?? "2026-01"} /></label>
        <label>Vale até a competência<input type="month" name="vigenciaFim" defaultValue={r?.vigenciaFim ?? ""} /></label>
        <label className="linha" style={{ alignSelf: "end" }}><input type="checkbox" name="ativa" defaultChecked={r?.ativa ?? true} /> Ativa</label>
      </div>
      <label>Descrição / base legal<textarea name="descricao" defaultValue={r?.descricao ?? ""} /></label>
      <p className="suave">
        Quando a regra mudar (ex.: novo prazo a partir de uma data), preencha &quot;Vale até&quot; nesta e crie uma nova regra
        a partir da competência seguinte. Assim o histórico continua correto. Feriados ainda não são considerados.
      </p>
      <div className="acoes"><BotaoEnviar>Salvar regra</BotaoEnviar></div>
    </Formulario>
  );
}
