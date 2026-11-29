import { createApp } from 'vue'
import App from './App.vue'
import router from './router'
import { notificar } from './services/notificaciones'

const app = createApp(App)

// Último recurso para errores no controlados en componentes (incluye promesas
// rechazadas en eventos y hooks). Los errores de la API ya fueron notificados
// por el interceptor de Axios, así que no se repiten.
app.config.errorHandler = (error) => {
  if (error?.notificado) return
  console.error(error)
  notificar.error('Ocurrió un error inesperado. Intentá nuevamente.')
}

app.use(router).mount('#app')
