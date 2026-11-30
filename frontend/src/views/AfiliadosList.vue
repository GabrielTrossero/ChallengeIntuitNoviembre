<template>
  <div>
    <div class="encabezado">
      <h2>Afiliados</h2>
      <label class="filtro">
        <input v-model="mostrarInactivos" type="checkbox" @change="cargar" />
        Mostrar dados de baja
      </label>
    </div>
    <table v-if="afiliados.length">
      <thead>
        <tr>
          <th>#</th>
          <th>Nombre</th>
          <th>DNI</th>
          <th>Email</th>
          <th>Teléfono</th>
          <th>Plan</th>
          <th>Consultas usadas</th>
          <th>Bloqueado</th>
          <th>Acciones</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="a in afiliados" :key="a.id" :class="{ inactivo: !a.isActive }">
          <td>{{ a.id }}</td>
          <td>
            {{ a.nombreCompleto }}
            <span v-if="!a.isActive" class="etiqueta-baja">Dado de baja</span>
          </td>
          <td>{{ a.dni }}</td>
          <td>{{ a.email }}</td>
          <td>{{ a.telefono }}</td>
          <td>{{ a.plan }}</td>
          <td>{{ a.consultasUsadas }}</td>
          <td>
            <span v-if="a.bloqueado" style="color: #d32f2f; font-weight: 600">Sí</span>
            <span v-else style="color: #388e3c">No</span>
          </td>
          <td class="acciones">
            <button v-if="!a.isActive" :disabled="procesando" @click="reactivar(a.id)">Reactivar</button>
            <template v-else-if="confirmandoBaja === a.id">
              <span class="pregunta">¿Confirmar baja?</span>
              <button class="btn-danger" :disabled="procesando" @click="darDeBaja(a.id)">Sí</button>
              <button class="btn-secundario" :disabled="procesando" @click="confirmandoBaja = null">No</button>
            </template>
            <button v-else class="btn-danger" @click="confirmandoBaja = a.id">Dar de baja</button>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-else>{{ mostrarInactivos ? 'No hay afiliados registrados.' : 'No hay afiliados activos.' }}</p>
  </div>
</template>

<script>
import { afiliadosApi } from '../services/api'
import { notificar } from '../services/notificaciones'

// Los errores de la API los notifica el interceptor de Axios.
export default {
  name: 'AfiliadosList',
  data() {
    return {
      afiliados: [],
      mostrarInactivos: false,
      // Id del afiliado cuya baja se está confirmando (null si ninguno)
      confirmandoBaja: null,
      procesando: false
    }
  },
  mounted() {
    this.cargar()
  },
  methods: {
    async cargar() {
      this.confirmandoBaja = null
      const res = await afiliadosApi.getAll(this.mostrarInactivos)
      this.afiliados = res.data
    },
    reemplazar(afiliado) {
      this.afiliados = this.afiliados.map(a => (a.id === afiliado.id ? afiliado : a))
    },
    // Baja lógica: el afiliado deja de listarse pero conserva su historial.
    async darDeBaja(id) {
      this.procesando = true
      try {
        await afiliadosApi.darDeBaja(id)
        if (this.mostrarInactivos) {
          const afiliado = this.afiliados.find(a => a.id === id)
          this.reemplazar({ ...afiliado, isActive: false })
        } else {
          this.afiliados = this.afiliados.filter(a => a.id !== id)
        }
        notificar.exito('Afiliado dado de baja.')
      } finally {
        this.procesando = false
        this.confirmandoBaja = null
      }
    },
    // No requiere confirmación: no es destructivo y se puede volver a dar de baja.
    async reactivar(id) {
      this.procesando = true
      try {
        const res = await afiliadosApi.reactivar(id)
        this.reemplazar(res.data)
        notificar.exito('Afiliado reactivado.')
      } finally {
        this.procesando = false
      }
    }
  }
}
</script>

<style scoped>
.encabezado {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
}
.filtro {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 14px;
  color: #555;
  cursor: pointer;
}
tr.inactivo td {
  color: #999;
  background: #fafafa;
}
.etiqueta-baja {
  display: inline-block;
  margin-left: 6px;
  padding: 2px 8px;
  border-radius: 10px;
  background: #e2e3e5;
  color: #555;
  font-size: 11px;
  font-weight: 600;
  white-space: nowrap;
}
.acciones button {
  white-space: nowrap;
}
.acciones button + button {
  margin-left: 6px;
}
.pregunta {
  display: block;
  margin-bottom: 6px;
  white-space: nowrap;
  font-size: 13px;
  font-weight: 600;
  color: #b71c1c;
}
.btn-secundario {
  background: #e0e0e0;
  color: #333;
}
.btn-secundario:hover {
  background: #cfcfcf;
}
</style>
