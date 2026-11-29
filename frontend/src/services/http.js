import axios from 'axios'
import { notificar } from './notificaciones'

/**
 * Cliente HTTP único de la aplicación.
 * El interceptor de respuesta centraliza el manejo de errores: clasifica cada
 * error, arma un mensaje para el usuario y lo muestra como notificación.
 * Los componentes no necesitan manejar errores de la API.
 */
export const http = axios.create({
  baseURL: 'http://localhost:5000',
  timeout: 10000
})

export const TipoError = {
  RED: 'red',
  TIMEOUT: 'timeout',
  NEGOCIO: 'negocio',
  NO_ENCONTRADO: 'no-encontrado',
  VALIDACION: 'validacion',
  CLIENTE: 'cliente',
  SERVIDOR: 'servidor',
  DESCONOCIDO: 'desconocido'
}

/**
 * Clasifica un error de Axios y devuelve { tipo, mensaje }.
 * El mensaje de negocio que envía el backend ({ mensaje: '...' }) tiene prioridad.
 */
export function clasificarError(error) {
  if (error?.code === 'ECONNABORTED' || error?.code === 'ETIMEDOUT') {
    return { tipo: TipoError.TIMEOUT, mensaje: 'El servidor tardó demasiado en responder. Intentá nuevamente.' }
  }

  const respuesta = error?.response
  if (!respuesta) {
    if (error?.request) {
      return { tipo: TipoError.RED, mensaje: 'No se pudo conectar con el servidor. Verificá tu conexión o que el backend esté en ejecución.' }
    }
    return { tipo: TipoError.DESCONOCIDO, mensaje: 'Ocurrió un error inesperado. Intentá nuevamente.' }
  }

  const { status, data } = respuesta

  if (data?.mensaje) {
    return { tipo: TipoError.NEGOCIO, mensaje: data.mensaje }
  }
  if (status === 404) {
    return { tipo: TipoError.NO_ENCONTRADO, mensaje: 'No se encontró el recurso solicitado.' }
  }
  if (status >= 500) {
    return { tipo: TipoError.SERVIDOR, mensaje: 'Ocurrió un error en el servidor. Intentá nuevamente más tarde.' }
  }
  if (status >= 400 && data?.errors) {
    // Validación automática de ASP.NET (ProblemDetails con "errors")
    return { tipo: TipoError.VALIDACION, mensaje: 'Los datos enviados no son válidos. Revisá los campos e intentá nuevamente.' }
  }
  if (status >= 400) {
    return { tipo: TipoError.CLIENTE, mensaje: 'La solicitud no pudo procesarse. Revisá los datos e intentá nuevamente.' }
  }

  return { tipo: TipoError.DESCONOCIDO, mensaje: 'Ocurrió un error inesperado. Intentá nuevamente.' }
}

http.interceptors.response.use(
  respuesta => respuesta,
  error => {
    if (axios.isCancel(error)) return Promise.reject(error)

    const { tipo, mensaje } = clasificarError(error)
    error.tipo = tipo
    error.mensajeUsuario = mensaje
    // Marca el error como ya informado, para que el manejador global no lo repita
    error.notificado = true
    notificar.error(mensaje)

    return Promise.reject(error)
  }
)
