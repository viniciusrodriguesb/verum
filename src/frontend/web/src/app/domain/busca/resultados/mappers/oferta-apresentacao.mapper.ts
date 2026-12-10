import { OfertaResultado as OfertaDto } from '../../dtos/oferta-resultado.dto';
import { OfertaResultado } from '../models/oferta-resultado.model';

export function apresentarOferta(dto: OfertaDto, agora = Date.now()): OfertaResultado {
  const host = new URL(dto.url).hostname.replace(/^www\./, '');

  const lojas = {
    'kabum.com.br': 'KaBuM!',
    'amazon.com.br': 'Amazon',
    'pichau.com.br': 'Pichau',
    'terabyteshop.com.br': 'TerabyteShop',
    'kalunga.com.br': 'Kalunga',
    'decathlon.com.br': 'Decathlon',
    'madeiramadeira.com.br': 'MadeiraMadeira',
    'nagem.com.br': 'Nagem',
  } as const;

  const condicao = dto.condicaoProduto;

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
    versaoProduto: dto.versaoProduto ?? null,
    condicaoProduto:
      condicao === 'Novo' || condicao === 'Usado' || condicao === 'Recondicionado'
        ? condicao
        : null,
    verificadaHaMinutos: Math.max(0, Math.floor((agora - Date.parse(dto.observadaEm)) / 60000)),
    destaque: 'comum',
    loja: {
      codigo: host === 'amazon.com.br' ? 'amazon' : host === 'kabum.com.br' ? 'kabum' : host,
      nome: lojas[host as keyof typeof lojas] ?? host,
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
