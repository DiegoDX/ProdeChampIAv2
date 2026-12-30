// Configuración de producción. La API está en Azure App Service, en otro dominio que el frontend:
// por eso la API debe permitir el origen del sitio en `Cors:AllowedOrigins`.
export const environment = {
  apiUrl: 'https://prode-api-dx.azurewebsites.net',
};
