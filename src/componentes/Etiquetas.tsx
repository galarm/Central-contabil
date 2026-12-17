import { STATUS_DOCUMENTO, type StatusDocumento } from "@/modulos/documentos/status";
import { VERIFICACOES } from "@/modulos/documentos/servico";

const CLASSE_STATUS: Record<StatusDocumento, string> = {
  recebido: "info",
  aguardando_identificacao: "alerta",
  identificado: "info",
  vinculado: "info",
  aguardando_conferencia: "alerta",
  processado: "ok",
  com_problema: "perigo",
  pendente_resolucao: "perigo",
};

export function EtiquetaStatus({ status }: { status: StatusDocumento }) {
  return <span className={`etiqueta ${CLASSE_STATUS[status]}`}>{STATUS_DOCUMENTO[status]}</span>;
}

const CLASSE_VERIF: Record<keyof typeof VERIFICACOES, string> = {
  pendente: "alerta",
  limpo: "ok",
  infectado: "perigo",
  indisponivel: "alerta",
  rejeitado: "perigo",
};

export function EtiquetaVerificacao({ v }: { v: keyof typeof VERIFICACOES }) {
  return <span className={`etiqueta ${CLASSE_VERIF[v]}`}>{VERIFICACOES[v]}</span>;
}

export function EtiquetaObrigacao({ situacao }: { situacao: "concluida" | "atrasada" | "vence_em_breve" | "em_dia" }) {
  const mapa = {
    concluida: ["ok", "Concluída"],
    atrasada: ["perigo", "Atrasada"],
    vence_em_breve: ["alerta", "Vence em breve"],
    em_dia: ["info", "No prazo"],
  } as const;
  const [c, t] = mapa[situacao];
  return <span className={`etiqueta ${c}`}>{t}</span>;
}
