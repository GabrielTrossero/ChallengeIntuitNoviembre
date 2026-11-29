import { http } from './http'

export const consultasApi = {
  getAll:             ()          => http.get('/consultas'),
  getById:            (id)        => http.get(`/consultas/${id}`),
  create:             (data)      => http.post('/consultas', data),
  confirmar:          (id)        => http.post(`/consultas/${id}/confirmar`),
  cancelar:           (id)        => http.get(`/consultas/cancelar/${id}`),
  marcarInasistencia: (id)        => http.post(`/consultas/${id}/inasistencia`),
  registrarAtencion:  (id)        => http.post(`/consultas/${id}/atencion`)
}

export const afiliadosApi = {
  getAll:  ()          => http.get('/afiliados'),
  getById: (id)        => http.get(`/afiliados/${id}`),
  create:  (data)      => http.post('/afiliados', data),
  update:  (id, data)  => http.put(`/afiliados/${id}`, data),
  delete:  (id)        => http.delete(`/afiliados/${id}`)
}

export const profesionalesApi = {
  getAll: () => http.get('/profesionales')
}

export const sedesApi = {
  getAll: () => http.get('/sedes')
}
