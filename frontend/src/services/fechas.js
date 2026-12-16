// hourCycle explícito: el formato por defecto de 'es-AR' es de 12 horas sin a. m./p. m.,
// así que un turno de las 16:00 se veía igual que uno de las 04:00.
const formatoFechaHora = new Intl.DateTimeFormat('es-AR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23'
})

export function formatearFechaHora(fecha) {
  return formatoFechaHora.format(new Date(fecha))
}
