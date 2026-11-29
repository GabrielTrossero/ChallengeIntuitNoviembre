<template>
  <div class="card" style="max-width: 560px">
    <h2>Nueva consulta</h2>
    <p class="nota-obligatorios"><span class="requerido">*</span> Campos obligatorios</p>
    <form novalidate @submit.prevent="guardar">
      <div class="form-group">
        <label for="afiliadoId">Afiliado <span class="requerido">*</span></label>
        <select
          id="afiliadoId"
          ref="afiliadoId"
          v-model="form.afiliadoId"
          :class="{ invalido: errores.afiliadoId }"
          :aria-invalid="!!errores.afiliadoId"
          aria-describedby="error-afiliadoId"
          @change="limpiarError('afiliadoId')"
        >
          <option value="">Seleccioná un afiliado</option>
          <option v-for="a in afiliados" :key="a.id" :value="a.id">
            {{ a.nombreCompleto }} — DNI {{ a.dni }}
          </option>
        </select>
        <p v-if="errores.afiliadoId" id="error-afiliadoId" class="error-campo">{{ errores.afiliadoId }}</p>
      </div>

      <div class="form-group">
        <label for="profesionalId">Profesional <span class="requerido">*</span></label>
        <select
          id="profesionalId"
          ref="profesionalId"
          v-model="form.profesionalId"
          :class="{ invalido: errores.profesionalId }"
          :aria-invalid="!!errores.profesionalId"
          aria-describedby="error-profesionalId"
          @change="limpiarError('profesionalId')"
        >
          <option value="">Seleccioná un profesional</option>
          <option v-for="p in profesionales" :key="p.id" :value="p.id">
            {{ p.nombreCompleto }} — {{ p.especialidad }}
          </option>
        </select>
        <p v-if="errores.profesionalId" id="error-profesionalId" class="error-campo">{{ errores.profesionalId }}</p>
      </div>

      <div class="form-group">
        <label for="modalidad">Modalidad <span class="requerido">*</span></label>
        <select
          id="modalidad"
          ref="modalidad"
          v-model="form.modalidad"
          :class="{ invalido: errores.modalidad }"
          :aria-invalid="!!errores.modalidad"
          aria-describedby="error-modalidad"
          @change="limpiarError('modalidad')"
        >
          <option value="Presencial">Presencial</option>
          <option value="Virtual">Virtual</option>
        </select>
        <p v-if="errores.modalidad" id="error-modalidad" class="error-campo">{{ errores.modalidad }}</p>
      </div>

      <div class="form-group">
        <label for="fechaHora">Fecha y hora <span class="requerido">*</span></label>
        <input
          id="fechaHora"
          ref="fechaHora"
          v-model="form.fechaHora"
          type="datetime-local"
          :min="fechaMinima"
          :class="{ invalido: errores.fechaHora }"
          :aria-invalid="!!errores.fechaHora"
          aria-describedby="error-fechaHora"
          @input="limpiarError('fechaHora')"
        />
        <p v-if="errores.fechaHora" id="error-fechaHora" class="error-campo">{{ errores.fechaHora }}</p>
      </div>

      <div class="form-group">
        <label for="motivo">Motivo <span class="opcional">(opcional)</span></label>
        <input
          id="motivo"
          v-model="form.motivo"
          type="text"
          placeholder="Motivo de la consulta"
        />
      </div>

      <button type="submit" :disabled="enviando">
        {{ enviando ? 'Guardando...' : 'Confirmar consulta' }}
      </button>
    </form>
  </div>
</template>

<script>
import { consultasApi, afiliadosApi, profesionalesApi } from '../services/api'
import { notificar } from '../services/notificaciones'

// Orden de los campos en pantalla: se usa para enfocar el primero con error.
const CAMPOS = ['afiliadoId', 'profesionalId', 'modalidad', 'fechaHora']

// Formato que espera <input type="datetime-local"> (hora local, sin segundos).
function aFechaLocal(fecha) {
  const p = n => String(n).padStart(2, '0')
  return `${fecha.getFullYear()}-${p(fecha.getMonth() + 1)}-${p(fecha.getDate())}T${p(fecha.getHours())}:${p(fecha.getMinutes())}`
}

// Los errores de la API los notifica el interceptor de Axios.
// Los errores de validación se muestran en cada campo.
export default {
  name: 'ConsultaNueva',
  data() {
    return {
      form: {
        afiliadoId: '',
        profesionalId: '',
        modalidad: 'Presencial',
        fechaHora: '',
        motivo: ''
      },
      errores: {},
      enviando: false,
      afiliados: [],
      profesionales: []
    }
  },
  computed: {
    fechaMinima() {
      return aFechaLocal(new Date())
    }
  },
  async mounted() {
    const [aRes, pRes] = await Promise.all([afiliadosApi.getAll(), profesionalesApi.getAll()])
    this.afiliados = aRes.data
    this.profesionales = pRes.data
  },
  methods: {
    validar() {
      const errores = {}
      if (!this.form.afiliadoId) errores.afiliadoId = 'Seleccioná un afiliado.'
      if (!this.form.profesionalId) errores.profesionalId = 'Seleccioná un profesional.'
      if (!this.form.modalidad) errores.modalidad = 'Seleccioná una modalidad.'
      if (!this.form.fechaHora) {
        errores.fechaHora = 'Ingresá la fecha y hora de la consulta.'
      } else if (new Date(this.form.fechaHora) <= new Date()) {
        errores.fechaHora = 'La fecha y hora debe ser posterior al momento actual.'
      }
      return errores
    },
    limpiarError(campo) {
      if (this.errores[campo]) {
        const { [campo]: _, ...resto } = this.errores
        this.errores = resto
      }
    },
    enfocarPrimerError() {
      const primero = CAMPOS.find(c => this.errores[c])
      if (primero) this.$nextTick(() => this.$refs[primero]?.focus())
    },
    async guardar() {
      this.errores = this.validar()
      if (Object.keys(this.errores).length) {
        this.enfocarPrimerError()
        return
      }

      this.enviando = true
      try {
        const res = await consultasApi.create({
          afiliadoId: Number(this.form.afiliadoId),
          profesionalId: Number(this.form.profesionalId),
          modalidad: this.form.modalidad,
          fechaHora: this.form.fechaHora,
          motivo: this.form.motivo.trim()
        })
        notificar.exito(`Consulta #${res.data.id} creada.`)
        this.$router.push('/consultas')
      } catch (error) {
        // Si el backend rechaza campos puntuales, se marcan en el formulario
        // (el interceptor ya mostró la notificación con el mensaje general).
        const erroresBackend = error?.response?.data?.errores
        if (erroresBackend) {
          this.errores = erroresBackend
          this.enfocarPrimerError()
        }
      } finally {
        this.enviando = false
      }
    }
  }
}
</script>

<style scoped>
.opcional {
  font-weight: 400;
  color: #888;
}
.nota-obligatorios {
  margin: -8px 0 16px;
  font-size: 13px;
  color: #666;
}
</style>
