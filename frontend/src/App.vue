<template>
  <div>
    <nav class="navbar">
      <span class="brand">Consultas de Afiliados</span>
      <div class="links">
        <router-link to="/consultas">Consultas</router-link>
        <router-link to="/consultas/nuevo">Nueva consulta</router-link>
        <router-link to="/afiliados">Afiliados</router-link>
      </div>
    </nav>
    <main class="main-content">
      <router-view />
    </main>
    <Notificaciones />
  </div>
</template>

<script>
import Notificaciones from './components/Notificaciones.vue'

export default {
  name: 'App',
  components: { Notificaciones }
}
</script>

<style>
.navbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0 24px;
  height: 56px;
  background: #1a73e8;
  color: #fff;
}
.brand {
  font-weight: 600;
  font-size: 18px;
}
.links a {
  color: #fff;
  text-decoration: none;
  margin-left: 24px;
  font-size: 14px;
  opacity: 0.85;
}
.links a.router-link-active {
  opacity: 1;
  font-weight: 600;
  border-bottom: 2px solid #fff;
  padding-bottom: 2px;
}
.main-content {
  padding: 32px 24px;
  max-width: 1100px;
  margin: 0 auto;
}
table {
  width: 100%;
  border-collapse: collapse;
  background: #fff;
  border-radius: 6px;
  overflow: hidden;
  box-shadow: 0 1px 4px rgba(0,0,0,.08);
}
th, td {
  padding: 12px 16px;
  text-align: left;
  font-size: 14px;
}
th {
  background: #f0f4f8;
  font-weight: 600;
  color: #555;
}
tr:not(:last-child) td {
  border-bottom: 1px solid #eee;
}
button {
  padding: 6px 14px;
  border: none;
  border-radius: 4px;
  cursor: pointer;
  font-size: 13px;
  background: #1a73e8;
  color: #fff;
}
button:hover { background: #1558b0; }
.btn-danger { background: #d32f2f; }
.btn-danger:hover { background: #b71c1c; }
.form-group {
  margin-bottom: 18px;
}
.form-group label {
  display: block;
  font-size: 13px;
  font-weight: 600;
  margin-bottom: 6px;
  color: #555;
}
.form-group input,
.form-group select {
  width: 100%;
  padding: 9px 12px;
  border: 1px solid #ccc;
  border-radius: 4px;
  font-size: 14px;
}
.form-group input.invalido,
.form-group select.invalido {
  border-color: #d32f2f;
  background: #fff8f8;
}
.form-group input.invalido:focus,
.form-group select.invalido:focus {
  outline: 2px solid rgba(211, 47, 47, .25);
}
.error-campo {
  margin-top: 6px;
  font-size: 13px;
  color: #d32f2f;
}
button:disabled {
  opacity: .6;
  cursor: not-allowed;
}
.requerido {
  color: #d32f2f;
}
.card {
  background: #fff;
  border-radius: 6px;
  padding: 24px;
  box-shadow: 0 1px 4px rgba(0,0,0,.08);
}
h2 {
  margin-bottom: 20px;
  font-size: 20px;
}
</style>
