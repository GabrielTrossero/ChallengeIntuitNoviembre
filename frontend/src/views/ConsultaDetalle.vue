<template>
  <div>
    <router-link to="/consultas" style="font-size:14px; color:#1a73e8">← Volver a consultas</router-link>
    <div v-if="consulta" class="card" style="margin-top: 20px; max-width: 560px">
      <h2>Consulta #{{ consulta.id }}</h2>
      <div class="detail-row"><span class="label">Afiliado</span><span>{{ consulta.afiliado?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">DNI</span><span>{{ consulta.afiliado?.dni }}</span></div>
      <div class="detail-row"><span class="label">Profesional</span><span>{{ consulta.profesional?.nombreCompleto }}</span></div>
      <div class="detail-row"><span class="label">Especialidad</span><span>{{ consulta.profesional?.especialidad?.nombre }}</span></div>
      <div class="detail-row"><span class="label">Fecha y hora</span><span>{{ formatFecha(consulta.fechaHora) }}</span></div>
      <div class="detail-row"><span class="label">Modalidad</span><span>{{ consulta.modalidad }}</span></div>
      <div class="detail-row"><span class="label">Estado</span><span>{{ consulta.estado }}</span></div>
      <div class="detail-row"><span class="label">Motivo</span><span>{{ consulta.motivo }}</span></div>

      <div v-if="consulta.accionesDisponibles?.length"
           style="display: flex; gap: 10px; margin-top: 24px">
        <button v-if="puede('Confirmado')" @click="ejecutar(consultasApi.confirmar, 'Consulta confirmada.')">Confirmar</button>
        <button v-if="puede('Atendido')" @click="ejecutar(consultasApi.registrarAtencion, 'Atención registrada.')">Registrar atención</button>
        <button v-if="puede('Inasistencia')" @click="ejecutar(consultasApi.marcarInasistencia, 'Inasistencia registrada.')">Marcar inasistencia</button>
        <button v-if="puede('Cancelado')" class="btn-danger" @click="ejecutar(consultasApi.cancelar, 'Consulta cancelada.')">Cancelar consulta</button>
      </div>
      <p v-else-if="!consulta.transicionesPermitidas?.length" class="estado-final">La consulta está en un estado final y no admite cambios.</p>
      <p v-else class="estado-final">No hay acciones disponibles en este momento. La atención o la inasistencia se podrán registrar a partir de la fecha de la consulta.</p>
    </div>
    <p v-else-if="cargando">Cargando...</p>
    <p v-else style="margin-top: 20px">No se pudo cargar la consulta.</p>
  </div>
</template>

<script>
import { consultasApi } from '../services/api'
import { notificar } from '../services/notificaciones'
import { formatearFechaHora } from '../services/fechas'

export default {
  name: 'ConsultaDetalle',
  data() {
    return {
      consultasApi,
      consulta: null,
      cargando: true
    }
  },
  async mounted() {
    try {
      const res = await consultasApi.getById(this.$route.params.id)
      this.consulta = res.data
    } finally {
      this.cargando = false
    }
  },
  methods: {
    formatFecha(fecha) {
      return formatearFechaHora(fecha)
    },
    puede(estado) {
      return this.consulta?.accionesDisponibles?.includes(estado) ?? false
    },
    async ejecutar(accion, mensajeExito) {
      const res = await accion(this.consulta.id)
      this.consulta = res.data
      notificar.exito(mensajeExito)
    }
  }
}
</script>

<style scoped>
.detail-row {
  display: flex;
  padding: 10px 0;
  border-bottom: 1px solid #f0f0f0;
  font-size: 14px;
}
.estado-final {
  margin-top: 24px;
  font-size: 14px;
  color: #666;
}
.label {
  width: 130px;
  font-weight: 600;
  color: #666;
  flex-shrink: 0;
}
</style>
