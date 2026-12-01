import { HttpInterceptorFn } from '@angular/common/http';

// Stub: deja pasar la petición sin cambios; la lógica se implementa en el issue #10.
export const authInterceptor: HttpInterceptorFn = (req, next) => next(req);
