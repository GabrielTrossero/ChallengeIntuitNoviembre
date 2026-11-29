import { reactive } from 'vue'

/**
 * Estado global de notificaciones (toasts).
 *
 * Es un estado reactivo compartido: cualquier parte de la aplicación
 * (componentes, el interceptor de Axios, etc.) agrega notificaciones a esta
 * lista, y el componente Notificaciones.vue, montado una sola vez en App.vue,
 * las muestra. Vue vuelve a dibujar el componente cuando la lista cambia.
 */
const notificaciones = reactive([])

const DURACION_MS = 5000
let siguienteId = 1

function agregar(tipo, mensaje) {
  const id = siguienteId++
  notificaciones.push({ id, tipo, mensaje })
  setTimeout(() => cerrar(id), DURACION_MS)
}

function cerrar(id) {
  const indice = notificaciones.findIndex(n => n.id === id)
  if (indice !== -1) notificaciones.splice(indice, 1)
}

export const notificar = {
  exito: mensaje => agregar('exito', mensaje),
  error: mensaje => agregar('error', mensaje)
}

export function useNotificaciones() {
  return { notificaciones, notificar, cerrar }
}
