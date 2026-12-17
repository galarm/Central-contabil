import { notFound } from "next/navigation";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { obterEmpresa } from "@/modulos/empresas/servico";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { atualizarEmpresaAcao } from "../../acoes";
import { CamposEmpresa } from "../../CamposEmpresa";

export const metadata = { title: "Editar empresa" };

export default async function EditarEmpresa({ params }: { params: Promise<{ id: string }> }) {
  const u = await exigirAdmin();
  const e = await obterEmpresa(u, (await params).id);
  if (!e) notFound();
  return (
    <>
      <div className="cabecalho"><h1>Editar: {e.razaoSocial}</h1></div>
      <div className="cartao">
        <Formulario acao={atualizarEmpresaAcao}>
          <input type="hidden" name="id" value={e.id} />
          <CamposEmpresa v={{ ...e, cnpj: formatarCnpj(e.cnpj) }} />
          <div className="acoes"><BotaoEnviar>Salvar alterações</BotaoEnviar></div>
        </Formulario>
      </div>
    </>
  );
}
