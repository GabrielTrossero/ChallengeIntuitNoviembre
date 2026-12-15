using ConsultasPlan.Models;

namespace ConsultasPlan.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db, TimeProvider reloj)
    {
        if (db.Sedes.Any()) return;

        var hoy = reloj.GetLocalNow().DateTime;
        var y = hoy.Year;

        var sedes = new[]
        {
            new Sede { Nombre = "Palermo",   Direccion = "Av. Santa Fe 3500, CABA" },
            new Sede { Nombre = "Belgrano",  Direccion = "Av. Cabildo 1200, CABA"  },
            new Sede { Nombre = "San Telmo", Direccion = "Defensa 850, CABA"       }
        };
        db.Sedes.AddRange(sedes);
        db.SaveChanges();

        // La migración PlanesYCoberturas ya crea "Nutrición" y "Plan Integral" con su cobertura:
        // se reutilizan para no duplicarlos y se crean solo si faltan.
        var clinicaMedica  = ObtenerOCrearEspecialidad(db, "Clínica Médica");
        var pediatria      = ObtenerOCrearEspecialidad(db, "Pediatría");
        var cardiologia    = ObtenerOCrearEspecialidad(db, "Cardiología");
        var nutricion      = ObtenerOCrearEspecialidad(db, "Nutrición");
        var traumatologia  = ObtenerOCrearEspecialidad(db, "Traumatología");
        var planIntegral   = ObtenerOCrearPlan(db, Plan.NombrePorDefecto);
        AsegurarCoberturaNutricion(db, planIntegral, nutricion);
        db.SaveChanges();

        var profesionales = new[]
        {
            new Profesional { NombreCompleto = "Dr. Alejandro Ríos",   EspecialidadId = clinicaMedica.Id, SedeId = sedes[0].Id },
            new Profesional { NombreCompleto = "Dra. Valentina Mora",  EspecialidadId = pediatria.Id,     SedeId = sedes[0].Id },
            new Profesional { NombreCompleto = "Dr. Carlos Benítez",   EspecialidadId = cardiologia.Id,   SedeId = sedes[1].Id },
            new Profesional { NombreCompleto = "Lic. Julieta Arana",   EspecialidadId = nutricion.Id,     SedeId = sedes[1].Id },
            new Profesional { NombreCompleto = "Lic. Tomás Ibarra",    EspecialidadId = nutricion.Id,     SedeId = sedes[2].Id },
            new Profesional { NombreCompleto = "Dr. Martín Gutiérrez", EspecialidadId = traumatologia.Id, SedeId = sedes[2].Id }
        };
        db.Profesionales.AddRange(profesionales);
        db.SaveChanges();

        var clinica = profesionales[0];
        var cardio  = profesionales[2];
        var nutri1  = profesionales[3];
        var nutri2  = profesionales[4];

        Afiliado A(string nombre, string dni, string email, string tel, bool bloqueado, DateTime? fechaBloqueo, DateTime alta) =>
            new Afiliado
            {
                NombreCompleto = nombre, DNI = dni, Email = email, Telefono = tel, PlanId = planIntegral.Id,
                Bloqueado = bloqueado, FechaBloqueo = fechaBloqueo,
                createdAt = alta, isActive = true
            };

        var afiliados = new[]
        {
            A("Gonzalo Herrera",   "28445123", "gonzalo.herrera@gmail.com", "1145678901", false, null, new DateTime(y - 1, 11, 4)),
            A("Mariana López",     "31202456", "mariana.lopez@hotmail.com", "1167891234", false, null, new DateTime(y - 1, 12, 14)),
            A("Roberto Quintana",  "25789012", "roberto.q@gmail.com",       "1156789012", false, null, new DateTime(y - 1, 12, 23)),
            A("Sofía Vargas",      "35123789", "sofia.vargas@yahoo.com",    "1178901234", false, null, new DateTime(y - 1, 12, 30)),
            A("Diego Fernández",   "29876543", "diegofernandez@gmail.com",  "1134567890", false, null, new DateTime(y - 1, 10, 25)),
            A("Laura Giménez",     "33456789", "lauragimenez@gmail.com",    "1189012345", false, null, new DateTime(y, 1, 4)),
            A("Facundo Sosa",      "27345678", "facundo.sosa@outlook.com",  "1112345678", true,  new DateTime(y, 4, 19), new DateTime(y - 1, 10, 27)),
            A("Carolina Méndez",   "36901234", "carolina.mendez@gmail.com", "1190123456", false, null, new DateTime(y - 2, 3, 14))
        };
        db.Afiliados.AddRange(afiliados);
        db.SaveChanges();

        void C(Afiliado a, Profesional p, DateTime fecha, EstadoConsulta estado, ModalidadConsulta modalidad, string motivo)
        {
            var consulta = new Consulta
            {
                AfiliadoId = a.Id,
                ProfesionalId = p.Id,
                FechaHora = fecha,
                Modalidad = modalidad,
                FechaCreacion = fecha < hoy ? fecha.AddDays(-5) : hoy,
                Motivo = motivo
            };
            db.Consultas.Add(consulta);
            // Son datos de ejemplo que ya ocurrieron: se cargan como filas existentes,
            // no como operaciones de negocio, por eso el estado se escribe a través de EF.
            db.Entry(consulta).Property(c => c.Estado).CurrentValue = estado;
        }

        // 1: sin historial de nutrición
        C(afiliados[0], clinica, hoy.Date.AddDays(10).AddHours(9), EstadoConsulta.Pendiente, ModalidadConsulta.Presencial, "Control anual");

        // 2: 5 consultas de nutrición en el año (junio a octubre)
        for (var m = 6; m <= 10; m++)
            C(afiliados[1], nutri1, new DateTime(y, m, 10, 11, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Presencial, "Seguimiento nutricional");

        // 3: 6 consultas de nutrición en el año (enero a junio)
        for (var m = 1; m <= 6; m++)
            C(afiliados[2], nutri2, new DateTime(y, m, 10, 10, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Presencial, "Seguimiento nutricional");

        // 4: ya tuvo una consulta de nutrición en el mes corriente
        C(afiliados[3], nutri1, new DateTime(y, hoy.Month, 1, 10, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Presencial, "Plan alimentario");

        // 5: una virtual atendida y una presencial cancelada
        var mesAnterior = hoy.AddMonths(-1);
        var dosMesesAtras = hoy.AddMonths(-2);
        C(afiliados[4], nutri1, new DateTime(mesAnterior.Year, mesAnterior.Month, 15, 16, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Virtual, "Consulta de seguimiento");
        C(afiliados[4], nutri2, new DateTime(dosMesesAtras.Year, dosMesesAtras.Month, 15, 16, 0, 0), EstadoConsulta.Cancelado, ModalidadConsulta.Presencial, "Primera consulta");

        // 6: una inasistencia y una consulta futura
        C(afiliados[5], nutri2, new DateTime(mesAnterior.Year, mesAnterior.Month, 20, 9, 0, 0), EstadoConsulta.Inasistencia, ModalidadConsulta.Presencial, "Control de peso");
        C(afiliados[5], nutri1, hoy.Date.AddDays(20).AddHours(15), EstadoConsulta.Pendiente, ModalidadConsulta.Presencial, "Control de peso");

        // 7: afiliado bloqueado
        C(afiliados[6], clinica, new DateTime(y, 2, 12, 9, 0, 0), EstadoConsulta.Cancelado, ModalidadConsulta.Presencial, "Chequeo general");

        // 8: consulta de nutrición del año anterior y una de cardiología de este año
        C(afiliados[7], nutri1, new DateTime(y - 1, 12, 15, 11, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Presencial, "Plan alimentario");
        C(afiliados[7], cardio, new DateTime(y, 3, 8, 11, 0, 0), EstadoConsulta.Atendido, ModalidadConsulta.Presencial, "Electrocardiograma de rutina");

        db.SaveChanges();
    }

    private static Especialidad ObtenerOCrearEspecialidad(AppDbContext db, string nombre)
    {
        var especialidad = db.Especialidades.FirstOrDefault(e => e.Nombre == nombre);
        if (especialidad != null) return especialidad;

        especialidad = new Especialidad { Nombre = nombre };
        db.Especialidades.Add(especialidad);
        db.SaveChanges();
        return especialidad;
    }

    private static Plan ObtenerOCrearPlan(AppDbContext db, string nombre)
    {
        var plan = db.Planes.FirstOrDefault(p => p.Nombre == nombre);
        if (plan != null) return plan;

        plan = new Plan { Nombre = nombre };
        db.Planes.Add(plan);
        db.SaveChanges();
        return plan;
    }

    private static void AsegurarCoberturaNutricion(AppDbContext db, Plan plan, Especialidad nutricion)
    {
        if (db.Coberturas.Any(c => c.PlanId == plan.Id && c.EspecialidadId == nutricion.Id)) return;

        db.Coberturas.Add(new Cobertura
        {
            PlanId = plan.Id,
            EspecialidadId = nutricion.Id,
            Limites =
            {
                new LimiteCobertura { Periodo = PeriodoLimite.Anual, Modalidad = ModalidadConsulta.Presencial, Cantidad = 6 },
                new LimiteCobertura { Periodo = PeriodoLimite.Mensual, Modalidad = ModalidadConsulta.Presencial, Cantidad = 1 }
            }
        });
    }
}
