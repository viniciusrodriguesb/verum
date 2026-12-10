import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';

import { SILENCIAR_AVISO_API } from '../configuracoes/requisicoes-api.config';
import { AvisosApiService } from '../services/avisos-api.service';
import { mensagemErroApi } from '../utils/mensagem-erro-api';

export const errosApiInterceptor: HttpInterceptorFn = (requisicao, next) => {
  const avisos = inject(AvisosApiService);

  return next(requisicao).pipe(
    catchError((erro: unknown) => {
      if (!requisicao.context.get(SILENCIAR_AVISO_API)) avisos.mostrar(mensagemErroApi(erro));

      return throwError(() => erro);
    }),
  );
};
