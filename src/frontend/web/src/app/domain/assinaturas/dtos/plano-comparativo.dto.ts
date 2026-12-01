export interface PlanoComparativo {
  codigo: string;
  buscasDiarias: number;
  exigeConta: boolean;
  valorMensal: number | null;
  moeda: string;
  contratacaoDisponivel: boolean;
  limiteRadares: number;
  intervaloRadarMinutos: number;
  radarDisponivel: boolean;
}
