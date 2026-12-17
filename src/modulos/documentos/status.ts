/** Ciclo de vida dos documentos (função pura, testada). */

export const STATUS_DOCUMENTO = {
  recebido: "Recebido",
  aguardando_identificacao: "Aguardando identificação",
  identificado: "Identificado",
  vinculado: "Vinculado à empresa",
  aguardando_conferencia: "Aguardando conferência",
  processado: "Processado",
  com_problema: "Com problema",
  pendente_resolucao: "Pendente de resolução",
} as const;

export type StatusDocumento = keyof typeof STATUS_DOCUMENTO;

const TRANSICOES: Record<StatusDocumento, StatusDocumento[]> = {
  recebido: ["aguardando_identificacao", "vinculado", "com_problema"],
  aguardando_identificacao: ["identificado", "com_problema", "pendente_resolucao"],
  identificado: ["vinculado", "aguardando_identificacao", "com_problema", "pendente_resolucao"],
  vinculado: ["aguardando_conferencia", "com_problema", "pendente_resolucao"],
  aguardando_conferencia: ["processado", "vinculado", "com_problema", "pendente_resolucao"],
  processado: ["com_problema"],
  com_problema: ["pendente_resolucao", "aguardando_identificacao", "vinculado", "aguardando_conferencia"],
  pendente_resolucao: ["com_problema", "aguardando_identificacao", "vinculado", "aguardando_conferencia"],
};

/** Status que exigem o documento ligado a uma empresa. */
const EXIGEM_EMPRESA: StatusDocumento[] = ["identificado", "vinculado", "aguardando_conferencia", "processado"];

export type DocumentoParaTransicao = {
  status: StatusDocumento;
  empresaId: string | null;
  verificacao: "pendente" | "limpo" | "infectado" | "indisponivel" | "rejeitado";
};

/** Para quais status o usuário pode mover o documento agora. */
export function proximosStatus(doc: DocumentoParaTransicao): StatusDocumento[] {
  // Arquivo que não passou no antivírus/validação não anda no fluxo.
  if (doc.verificacao !== "limpo") return [];
  return TRANSICOES[doc.status].filter((s) => !EXIGEM_EMPRESA.includes(s) || doc.empresaId !== null);
}

export function podeMudarStatus(doc: DocumentoParaTransicao, novo: StatusDocumento): string | null {
  if (doc.verificacao !== "limpo")
    return "Este arquivo não foi liberado pela verificação de segurança e não pode mudar de status.";
  if (EXIGEM_EMPRESA.includes(novo) && doc.empresaId === null)
    return "Vincule o documento a uma empresa antes (pela triagem).";
  if (!TRANSICOES[doc.status].includes(novo))
    return `Não é possível ir de "${STATUS_DOCUMENTO[doc.status]}" para "${STATUS_DOCUMENTO[novo]}".`;
  return null;
}
