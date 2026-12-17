import { SITUACOES } from "@/modulos/empresas/servico";

type Valores = {
  razaoSocial?: string;
  nomeFantasia?: string | null;
  cnpj?: string;
  codigoDominio?: string | null;
  situacao?: string;
  observacoes?: string | null;
};

export function CamposEmpresa({ v = {} }: { v?: Valores }) {
  return (
    <div className="campos">
      <label style={{ gridColumn: "span 2" }}>
        Razão social *
        <input name="razaoSocial" required defaultValue={v.razaoSocial} />
      </label>
      <label>
        Nome fantasia
        <input name="nomeFantasia" defaultValue={v.nomeFantasia ?? ""} />
      </label>
      <label>
        CNPJ * <span className="suave">(numérico ou alfanumérico)</span>
        <input name="cnpj" required defaultValue={v.cnpj} placeholder="00.000.000/0000-00" maxLength={18} />
      </label>
      <label>
        Código no Domínio
        <input name="codigoDominio" defaultValue={v.codigoDominio ?? ""} />
      </label>
      <label>
        Situação
        <select name="situacao" defaultValue={v.situacao ?? "ativa"}>
          {Object.entries(SITUACOES).map(([k, r]) => (
            <option key={k} value={k}>{r}</option>
          ))}
        </select>
      </label>
      <label style={{ gridColumn: "1 / -1" }}>
        Observações
        <textarea name="observacoes" defaultValue={v.observacoes ?? ""} />
      </label>
    </div>
  );
}
