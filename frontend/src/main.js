import { createApp } from 'vue'
import App from './App.vue'
import router from './router'
import { notificar } from './services/notificaciones'

const app = createApp(App)

// Los errores de la API ya los notificó el interceptor (error.notificado): no se repiten.
app.config.errorHandler = (error) => {
  if (error?.notificado) return
  console.error(error)
  notificar.error('Ocurrió un error inesperado. Intentá nuevamente.')
}

app.use(router).mount('#app')
