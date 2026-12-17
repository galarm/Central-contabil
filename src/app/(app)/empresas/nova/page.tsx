import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { hojeISO } from "@/lib/datas";
import { REGIMES } from "@/modulos/empresas/regimes";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { criarEmpresaAcao } from "../acoes";
import { CamposEmpresa } from "../CamposEmpresa";

export const metadata = { title: "Nova empresa" };

export default async function NovaEmpresa() {
  await exigirAdmin();
  return (
    <>
      <div className="cabecalho"><h1>Nova empresa</h1></div>
      <div className="cartao">
        <Formulario acao={criarEmpresaAcao}>
          <CamposEmpresa />
          <h3>Regime tributário</h3>
          <div className="campos">
            <label>
              Regime *
              <select name="regime" required defaultValue="simples_nacional">
                {Object.entries(REGIMES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
              </select>
            </label>
            <label>
              Em vigor desde *
              <input name="regimeInicio" type="date" required defaultValue={`${hojeISO().slice(0, 4)}-01-01`} />
            </label>
          </div>
          <p className="suave">Contatos autorizados, responsáveis e mudanças de regime são cadastrados na tela da empresa, depois de salvar.</p>
          <div className="acoes"><BotaoEnviar>Salvar empresa</BotaoEnviar></div>
        </Formulario>
      </div>
    </>
  );
}
