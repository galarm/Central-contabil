import { notFound } from "next/navigation";
import { obterRegra } from "@/modulos/obrigacoes/servico";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { FormRegra } from "../FormRegra";

export const metadata = { title: "Editar regra" };

export default async function EditarRegra({ params }: { params: Promise<{ id: string }> }) {
  await exigirAdmin();
  const r = await obterRegra((await params).id);
  if (!r) notFound();
  return (
    <>
      <div className="cabecalho"><h1>Editar: {r.nome}</h1></div>
      <div className="cartao"><FormRegra r={r} /></div>
    </>
  );
}
