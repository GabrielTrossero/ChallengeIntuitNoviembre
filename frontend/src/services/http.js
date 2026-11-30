import axios from 'axios'
import { notificar } from './notificaciones'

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

  // Va antes que data.mensaje: en un 500 el backend también manda mensaje (con el
  // código para soporte), pero el error es del servidor, no una regla de negocio.
  if (status >= 500) {
    return {
      tipo: TipoError.SERVIDOR,
      mensaje: data?.mensaje ?? 'Ocurrió un error en el servidor. Intentá nuevamente más tarde.'
    }
  }
  if (data?.mensaje) {
    return { tipo: TipoError.NEGOCIO, mensaje: data.mensaje }
  }
  if (status === 404) {
    return { tipo: TipoError.NO_ENCONTRADO, mensaje: 'No se encontró el recurso solicitado.' }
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
    // Lo usa el errorHandler global de main.js para no notificar dos veces.
    error.notificado = true
    notificar.error(mensaje)

    return Promise.reject(error)
  }
)
