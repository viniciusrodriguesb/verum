import { OfertaResultado as OfertaDto } from '../../dtos/oferta-resultado.dto';
import { OfertaResultado } from '../models/oferta-resultado.model';

export function apresentarOferta(dto: OfertaDto, agora = Date.now()): OfertaResultado {
  const host = new URL(dto.url).hostname;

  const lojas = {
    'www.kabum.com.br': { codigo: 'kabum', nome: 'KaBuM!' },
    'www.amazon.com.br': { codigo: 'amazon', nome: 'Amazon' },
    'amazon.com.br': { codigo: 'amazon', nome: 'Amazon' },
  } as const;

  const loja = lojas[host as keyof typeof lojas] ?? { codigo: host, nome: host };

  return {
    id: dto.ofertaId,
    produtoId: dto.varianteId,
    produto: dto.nome,
    fabricante: '',
    preco: dto.preco,
    condicaoPreco: dto.condicaoPreco,
    vencida: !Number.isFinite(Date.parse(dto.validaAte)) || Date.parse(dto.validaAte) <= agora,
    quantidadeParcelas: null,
    valorParcela: null,
    freteGratis: null,
    produtoNovo: null,
    verificadaHaMinutos: Math.max(0, Math.floor((agora - Date.parse(dto.observadaEm)) / 60000)),
    pontuacaoRanking: dto.pontuacao / 10,
    destaque: 'comum',
    loja: {
      ...loja,
      confiavel: null,
    },
    avaliacao: {
      preco: dto.pontuacaoPreco / 10,
      confianca: dto.pontuacaoConfianca / 10,
      atualizacao: dto.pontuacaoAtualizacao / 10,
      resumo: dto.explicacao,
      fundamentos: dto.fundamentos,
    },
    imagemUrl: dto.imagemUrl,
    urlOferta: dto.url,
  };
}
