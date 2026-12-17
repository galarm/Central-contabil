import Link from "next/link";

export default function NaoEncontrado() {
  return (
    <main className="conteudo">
      <h1>Não encontrado</h1>
      <p>Esta página não existe ou você não tem acesso a ela.</p>
      <Link href="/">Voltar ao painel</Link>
    </main>
  );
}
