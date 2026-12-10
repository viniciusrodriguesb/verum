import { HttpContextToken } from '@angular/common/http';

export const TEMPO_LIMITE_API_MS = 15_000;

export const TEMPO_LIMITE_CHECKOUT_MS = 45_000;

export const SILENCIAR_AVISO_API = new HttpContextToken(() => false);
