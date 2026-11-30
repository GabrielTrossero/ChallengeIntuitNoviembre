import { http } from './http'

export const consultasApi = {
  getAll:             ()          => http.get('/consultas'),
  getById:            (id)        => http.get(`/consultas/${id}`),
  create:             (data)      => http.post('/consultas', data),
  confirmar:          (id)        => http.post(`/consultas/${id}/confirmar`),
  cancelar:           (id)        => http.post(`/consultas/${id}/cancelar`),
  marcarInasistencia: (id)        => http.post(`/consultas/${id}/inasistencia`),
  registrarAtencion:  (id)        => http.post(`/consultas/${id}/atencion`)
}

export const afiliadosApi = {
  getAll:  (incluirInactivos = false) => http.get('/afiliados', { params: incluirInactivos ? { incluirInactivos } : {} }),
  getById: (id)        => http.get(`/afiliados/${id}`),
  create:  (data)      => http.post('/afiliados', data),
  update:  (id, data)  => http.put(`/afiliados/${id}`, data),
  darDeBaja: (id)      => http.delete(`/afiliados/${id}`),
  reactivar: (id)      => http.post(`/afiliados/${id}/reactivar`)
}

export const profesionalesApi = {
  getAll: () => http.get('/profesionales')
}

export const sedesApi = {
  getAll: () => http.get('/sedes')
}
