import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { env } from "@/lib/env";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { opcoesEmpresas } from "@/modulos/empresas/servico";
import { CANAIS, TIPOS_DOCUMENTO } from "@/modulos/documentos/servico";
import { EXTENSOES_ACEITAS } from "@/modulos/documentos/tipo-arquivo";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { enviarDocumentoAcao } from "../acoes";

export const metadata = { title: "Enviar documento" };

export default async function EnviarDocumento({ searchParams }: { searchParams: Promise<{ empresa?: string }> }) {
  const u = await exigirUsuario();
  const { empresa } = await searchParams;
  const empresas = await opcoesEmpresas(u);
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Enviar documento</h1>
          <p>O arquivo passa por quarentena, validação de tipo e antivírus antes de ser liberado.</p>
        </div>
      </div>
      <div className="cartao">
        <Formulario acao={enviarDocumentoAcao} limparAoSalvar>
          <div className="campos">
            <label style={{ gridColumn: "1 / -1" }}>
              Arquivo * <span className="suave">({EXTENSOES_ACEITAS.join(", ")} — até {env().MAX_UPLOAD_MB} MB)</span>
              <input type="file" name="arquivo" required accept={EXTENSOES_ACEITAS.map((e) => "." + e).join(",")} />
            </label>
            <label style={{ gridColumn: "span 2" }}>
              Empresa <span className="suave">(deixe em branco se não souber — vai para a triagem)</span>
              <select name="empresaId" defaultValue={empresa ?? ""}>
                <option value="">— Não identificada (triagem) —</option>
                {empresas.map((e) => (
                  <option key={e.id} value={e.id}>{e.razaoSocial} · {formatarCnpj(e.cnpj)}</option>
                ))}
              </select>
            </label>
            <label>
              Tipo *
              <select name="tipo" required defaultValue="outro">
                {Object.entries(TIPOS_DOCUMENTO).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
              </select>
            </label>
            <label>
              Competência
              <input type="month" name="competencia" />
            </label>
            <label>
              Canal de origem *
              <select name="canalOrigem" required defaultValue="whatsapp">
                {Object.entries(CANAIS).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
              </select>
            </label>
            <label>
              Quem enviou (cliente)
              <input name="enviadoPor" placeholder="ex.: Maria, financeiro" />
            </label>
            <label style={{ gridColumn: "1 / -1" }}>
              Observação
              <textarea name="observacao" />
            </label>
          </div>
          <div className="acoes"><BotaoEnviar>Enviar</BotaoEnviar></div>
        </Formulario>
      </div>
    </>
  );
}
