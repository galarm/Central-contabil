/** Erros "esperados", cuja mensagem pode ser mostrada ao usuário. */
export class ErroValidacao extends Error {
  constructor(mensagem: string) {
    super(mensagem);
    this.name = "ErroValidacao";
  }
}

export function mensagemDeErro(e: unknown): string {
  if (e instanceof Error && (e.name === "ErroValidacao" || e.name === "ErroAcesso")) return e.message;
  // Erros inesperados: registra no servidor (sem dados sensíveis) e mostra mensagem genérica.
  console.error("Erro inesperado:", e instanceof Error ? e.message : e);
  return "Ocorreu um erro inesperado. Tente novamente ou avise o administrador.";
}
