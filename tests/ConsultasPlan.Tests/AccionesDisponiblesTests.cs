using ConsultasPlan.Models;
using static ConsultasPlan.Tests.ConsultaTests;

namespace ConsultasPlan.Tests;

public class AccionesDisponiblesTests
{
    private const int HorasMinimas = 24;
    private static readonly DateTime Ahora = new(2026, 6, 15, 12, 0, 0);

    private static IReadOnlyList<EstadoConsulta> Acciones(Consulta consulta, DateTime ahora)
    {
        consulta.CalcularAccionesDisponibles(ahora, HorasMinimas);
        return consulta.AccionesDisponibles!;
    }

    [Fact]
    public void SinCalcular_EsNull()
    {
        Assert.Null(NuevaConsulta(Ahora.AddDays(2)).AccionesDisponibles);
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente, 48, new[] { EstadoConsulta.Confirmado, EstadoConsulta.Cancelado })]
    [InlineData(EstadoConsulta.Pendiente, 24, new[] { EstadoConsulta.Confirmado, EstadoConsulta.Cancelado })]
    [InlineData(EstadoConsulta.Pendiente, 23, new[] { EstadoConsulta.Confirmado })]
    [InlineData(EstadoConsulta.Pendiente, 0, new[] { EstadoConsulta.Atendido, EstadoConsulta.Inasistencia })]
    [InlineData(EstadoConsulta.Pendiente, -24, new[] { EstadoConsulta.Atendido, EstadoConsulta.Inasistencia })]
    [InlineData(EstadoConsulta.Confirmado, 48, new[] { EstadoConsulta.Cancelado })]
    [InlineData(EstadoConsulta.Confirmado, 23, new EstadoConsulta[0])]
    [InlineData(EstadoConsulta.Confirmado, -24, new[] { EstadoConsulta.Atendido, EstadoConsulta.Inasistencia })]
    [InlineData(EstadoConsulta.Cancelado, 48, new EstadoConsulta[0])]
    [InlineData(EstadoConsulta.Atendido, -24, new EstadoConsulta[0])]
    [InlineData(EstadoConsulta.Inasistencia, -24, new EstadoConsulta[0])]
    public void ConsideranEstadoYFecha(EstadoConsulta estado, int horasHastaLaConsulta, EstadoConsulta[] esperadas)
    {
        var consulta = ConsultaEn(estado, Ahora.AddHours(horasHastaLaConsulta));

        Assert.Equal(esperadas, Acciones(consulta, Ahora));
    }

    [Fact]
    public void ConsultaDelAnioAnteriorSinCerrar_SoloAdmiteInasistencia()
    {
        var consulta = NuevaConsulta(new DateTime(2025, 12, 31, 23, 0, 0));

        Assert.Equal(new[] { EstadoConsulta.Inasistencia }, Acciones(consulta, Ahora));
    }

    [Fact]
    public void UsanElPlazoDeCancelacionRecibido()
    {
        var consulta = NuevaConsulta(Ahora.AddHours(30));

        consulta.CalcularAccionesDisponibles(Ahora, horasMinimasCancelacion: 48);

        Assert.Equal(new[] { EstadoConsulta.Confirmado }, consulta.AccionesDisponibles);
    }

    [Fact]
    public void NoCambianElEstado()
    {
        var consulta = NuevaConsulta(Ahora.AddDays(2));

        Acciones(consulta, Ahora);

        Assert.Equal(EstadoConsulta.Pendiente, consulta.Estado);
    }

    public static TheoryData<EstadoConsulta, int, EstadoConsulta> Combinaciones()
    {
        var datos = new TheoryData<EstadoConsulta, int, EstadoConsulta>();
        var acciones = new[]
        {
            EstadoConsulta.Confirmado, EstadoConsulta.Cancelado, EstadoConsulta.Atendido, EstadoConsulta.Inasistencia
        };
        // Desde una consulta del año anterior hasta una a más de 24 hs, pasando por cada borde.
        var horasHastaLaConsulta = new[] { -24 * 200, -24, -1, 0, 1, 23, 24, 25, 48 };
        foreach (var estado in Enum.GetValues<EstadoConsulta>())
            foreach (var horas in horasHastaLaConsulta)
                foreach (var accion in acciones)
                    datos.Add(estado, horas, accion);
        return datos;
    }

    // La garantía del punto: se ofrece una acción si y solo si ejecutarla tiene éxito.
    [Theory]
    [MemberData(nameof(Combinaciones))]
    public void UnaAccionSeOfreceSiYSoloSiSePuedeEjecutar(EstadoConsulta estado, int horasHastaLaConsulta,
        EstadoConsulta accion)
    {
        var fechaHora = Ahora.AddHours(horasHastaLaConsulta);
        var ofrecida = Acciones(ConsultaEn(estado, fechaHora), Ahora).Contains(accion);

        var ejecutada = Ejecutar(ConsultaEn(estado, fechaHora), accion, Ahora).EsExito;

        Assert.Equal(ejecutada, ofrecida);
    }
}
