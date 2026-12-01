import { isApiRequest } from './auth.interceptor';

// El token solo debe viajar al API propio. Se prueba con las dos formas de apiUrl:
// una URL absoluta (desarrollo) y vacía, es decir, el mismo origen (producción).
describe('isApiRequest', () => {
  describe('with absolute apiUrl', () => {
    const apiUrl = 'http://localhost:5231';

    it.each(['http://localhost:5231/leagues', 'http://localhost:5231'])(
      'isApiRequest_UrlInsideApi_ReturnsTrue (%s)',
      (url) => {
        expect(isApiRequest(url, apiUrl)).toBe(true);
      },
    );

    it.each([
      'http://localhost:52310/leagues',
      'http://localhost:5231.evil.example/leagues',
      'https://otro-dominio.example/recurso',
      '/leagues',
    ])('isApiRequest_UrlOutsideApi_ReturnsFalse (%s)', (url) => {
      expect(isApiRequest(url, apiUrl)).toBe(false);
    });
  });

  describe('with same-origin apiUrl', () => {
    it.each(['/leagues', '/auth/me', 'leagues'])(
      'isApiRequest_RelativeUrl_ReturnsTrue (%s)',
      (url) => {
        expect(isApiRequest(url, '')).toBe(true);
      },
    );

    it.each([
      'https://otro-dominio.example/recurso',
      'http://otro-dominio.example',
      '//otro-dominio.example/recurso',
      'data:text/plain,hola',
    ])('isApiRequest_OtherOriginUrl_ReturnsFalse (%s)', (url) => {
      expect(isApiRequest(url, '')).toBe(false);
    });
  });
});
