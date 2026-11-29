<template>
  <div class="notificaciones" :style="{ top: `${top}px` }" aria-live="polite">
    <TransitionGroup name="toast">
      <div
        v-for="n in notificaciones"
        :key="n.id"
        :class="['toast', `toast-${n.tipo}`]"
        :role="n.tipo === 'error' ? 'alert' : 'status'"
      >
        <span>{{ n.mensaje }}</span>
        <button type="button" class="cerrar" aria-label="Cerrar" @click="cerrar(n.id)">×</button>
      </div>
    </TransitionGroup>
  </div>
</template>

<script setup>
import { ref, onMounted, onBeforeUnmount } from 'vue'
import { useNotificaciones } from '../services/notificaciones'

const { notificaciones, cerrar } = useNotificaciones()

// Separación entre los toasts y el borde superior visible (o la barra de navegación).
const MARGEN = 16

// La barra de navegación no es fija: al hacer scroll sale de la pantalla.
// Los toasts se ubican debajo de la barra mientras se ve, y pegados al borde
// superior cuando ya no se ve, para no quedar flotando sobre el contenido.
const top = ref(MARGEN)
let frame = null

function calcularPosicion() {
  frame = null
  const barra = document.querySelector('.navbar')
  const bordeInferiorBarra = barra ? barra.getBoundingClientRect().bottom : 0
  top.value = Math.max(bordeInferiorBarra, 0) + MARGEN
}

// Limita el recálculo a una vez por cuadro de animación durante el scroll.
function programarCalculo() {
  if (frame === null) frame = requestAnimationFrame(calcularPosicion)
}

onMounted(() => {
  calcularPosicion()
  window.addEventListener('scroll', programarCalculo, { passive: true })
  window.addEventListener('resize', programarCalculo)
})

onBeforeUnmount(() => {
  window.removeEventListener('scroll', programarCalculo)
  window.removeEventListener('resize', programarCalculo)
  if (frame !== null) cancelAnimationFrame(frame)
})
</script>

<style scoped>
.notificaciones {
  position: fixed;
  right: 24px;
  z-index: 1000;
  display: flex;
  flex-direction: column;
  gap: 10px;
  width: 360px;
  max-width: calc(100vw - 48px);
}
.toast {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  padding: 12px 16px;
  border-radius: 6px;
  border-left: 4px solid;
  box-shadow: 0 4px 12px rgba(0, 0, 0, .15);
  font-size: 14px;
  background: #fff;
}
.toast-error {
  border-left-color: #d32f2f;
  background: #fdecea;
  color: #842029;
}
.toast-exito {
  border-left-color: #388e3c;
  background: #e8f5e9;
  color: #1b5e20;
}
.cerrar {
  padding: 0 4px;
  background: none;
  color: inherit;
  font-size: 18px;
  line-height: 1;
}
.cerrar:hover {
  background: none;
  opacity: .7;
}
.toast-enter-active,
.toast-leave-active {
  transition: all .25s ease;
}
.toast-enter-from,
.toast-leave-to {
  opacity: 0;
  transform: translateX(30px);
}
</style>
