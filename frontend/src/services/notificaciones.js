import { reactive } from 'vue'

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
