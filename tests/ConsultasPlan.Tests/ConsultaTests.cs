using ConsultasPlan.Models;
using ConsultasPlan.Services;

namespace ConsultasPlan.Tests;

// Pruebas de la entidad sola, sin base ni servicio: las reglas de estado viven en Consulta.
public class ConsultaTests
{
    private const int HorasMinimas = 24;
    private static readonly DateTime Ahora = new(2026, 6, 15, 12, 0, 0);

    internal static Consulta NuevaConsulta(DateTime fechaHora) => new() { FechaHora = fechaHora };

    // Llega a cada estado por los métodos de la entidad, con un "ahora" en el que la acción es válida.
    internal static Consulta ConsultaEn(EstadoConsulta estado, DateTime fechaHora)
    {
        var consulta = NuevaConsulta(fechaHora);
        var antes = fechaHora.AddDays(-2);
        var despues = fechaHora.AddHours(1);
        var resultado = estado switch
        {
            EstadoConsulta.Pendiente => Resultado.Exito(),
            EstadoConsulta.Confirmado => consulta.Confirmar(antes),
            EstadoConsulta.Cancelado => consulta.Cancelar(antes, HorasMinimas),
            EstadoConsulta.Atendido => consulta.RegistrarAtencion(despues),
            EstadoConsulta.Inasistencia => consulta.MarcarInasistencia(despues),
            _ => throw new ArgumentOutOfRangeException(nameof(estado))
        };
        Assert.True(resultado.EsExito);
        Assert.Equal(estado, consulta.Estado);
        return consulta;
    }

    internal static Resultado Ejecutar(Consulta consulta, EstadoConsulta destino, DateTime ahora) => destino switch
    {
        EstadoConsulta.Confirmado => consulta.Confirmar(ahora),
        EstadoConsulta.Cancelado => consulta.Cancelar(ahora, HorasMinimas),
        EstadoConsulta.Atendido => consulta.RegistrarAtencion(ahora),
        EstadoConsulta.Inasistencia => consulta.MarcarInasistencia(ahora),
        _ => throw new ArgumentOutOfRangeException(nameof(destino))
    };

    private static void AssertRechazada(Resultado resultado, Consulta consulta, EstadoConsulta estadoEsperado,
        string mensaje)
    {
        Assert.False(resultado.EsExito);
        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla!.Tipo);
        Assert.Equal(mensaje, resultado.Falla.Mensaje);
        Assert.Equal(estadoEsperado, consulta.Estado);
    }

    [Fact]
    public void NuevaConsulta_NaceEnPendiente()
    {
        Assert.Equal(EstadoConsulta.Pendiente, NuevaConsulta(Ahora.AddDays(5)).Estado);
    }

    [Theory]
    [InlineData(EstadoConsulta.Cancelado, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Cancelado, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Cancelado, EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Cancelado, EstadoConsulta.Inasistencia)]
    [InlineData(EstadoConsulta.Atendido, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Atendido, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Atendido, EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Atendido, EstadoConsulta.Inasistencia)]
    [InlineData(EstadoConsulta.Inasistencia, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Inasistencia, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Inasistencia, EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Inasistencia, EstadoConsulta.Inasistencia)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Confirmado)]
    public void TransicionNoPermitida_SeRechazaYNoCambiaElEstado(EstadoConsulta desde, EstadoConsulta destino)
    {
        var consulta = ConsultaEn(desde, Ahora.AddDays(-1));

        var resultado = Ejecutar(consulta, destino, Ahora);

        AssertRechazada(resultado, consulta, desde, $"No se puede pasar una consulta en estado {desde} a {destino}.");
    }

    [Fact]
    public void TransicionNoPermitida_SeInformaAntesQueLaFecha()
    {
        // Atendida y pasada: confirmarla falla por la matriz y también por la fecha.
        var consulta = ConsultaEn(EstadoConsulta.Atendido, Ahora.AddDays(-1));

        var resultado = consulta.Confirmar(Ahora);

        AssertRechazada(resultado, consulta, EstadoConsulta.Atendido,
            "No se puede pasar una consulta en estado Atendido a Confirmado.");
    }

    [Fact]
    public void Confirmar_ConsultaFutura_PasaAConfirmado()
    {
        var consulta = NuevaConsulta(Ahora.AddMinutes(1));

        Assert.True(consulta.Confirmar(Ahora).EsExito);
        Assert.Equal(EstadoConsulta.Confirmado, consulta.Estado);
    }

    [Fact]
    public void Confirmar_ConsultaEnElMomentoActual_SeRechaza()
    {
        var consulta = NuevaConsulta(Ahora);

        AssertRechazada(consulta.Confirmar(Ahora), consulta, EstadoConsulta.Pendiente,
            "No se puede confirmar una consulta cuya fecha ya pasó.");
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    public void Cancelar_ConExactamenteElPlazoMinimo_PasaACancelado(EstadoConsulta desde)
    {
        var consulta = ConsultaEn(desde, Ahora.AddHours(HorasMinimas));

        Assert.True(consulta.Cancelar(Ahora, HorasMinimas).EsExito);
        Assert.Equal(EstadoConsulta.Cancelado, consulta.Estado);
    }

    [Fact]
    public void Cancelar_ConMenosDelPlazoMinimo_SeRechaza()
    {
        var consulta = NuevaConsulta(Ahora.AddHours(HorasMinimas).AddMinutes(-1));

        AssertRechazada(consulta.Cancelar(Ahora, HorasMinimas), consulta, EstadoConsulta.Pendiente,
            "No se puede cancelar con menos de 24 horas de anticipación.");
    }

    [Fact]
    public void Cancelar_UsaElPlazoRecibido()
    {
        var consulta = NuevaConsulta(Ahora.AddHours(3));

        Assert.True(consulta.Cancelar(Ahora, horasMinimasCancelacion: 2).EsExito);
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    public void MarcarInasistencia_ConsultaQueYaOcurrio_PasaAInasistencia(EstadoConsulta desde)
    {
        var consulta = ConsultaEn(desde, Ahora);

        Assert.True(consulta.MarcarInasistencia(Ahora).EsExito);
        Assert.Equal(EstadoConsulta.Inasistencia, consulta.Estado);
    }

    [Fact]
    public void MarcarInasistencia_ConsultaFutura_SeRechaza()
    {
        var consulta = NuevaConsulta(Ahora.AddMinutes(1));

        AssertRechazada(consulta.MarcarInasistencia(Ahora), consulta, EstadoConsulta.Pendiente,
            "No se puede registrar una inasistencia sobre una consulta futura.");
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    public void RegistrarAtencion_ConsultaDelAnioQueYaOcurrio_PasaAAtendido(EstadoConsulta desde)
    {
        var consulta = ConsultaEn(desde, Ahora);

        Assert.True(consulta.RegistrarAtencion(Ahora).EsExito);
        Assert.Equal(EstadoConsulta.Atendido, consulta.Estado);
    }

    [Fact]
    public void RegistrarAtencion_ConsultaFutura_SeRechaza()
    {
        var consulta = NuevaConsulta(Ahora.AddMinutes(1));

        AssertRechazada(consulta.RegistrarAtencion(Ahora), consulta, EstadoConsulta.Pendiente,
            "No se puede registrar la atención de una consulta futura.");
    }

    [Fact]
    public void RegistrarAtencion_ConsultaDelAnioAnterior_SeRechaza()
    {
        var consulta = NuevaConsulta(new DateTime(2025, 12, 31, 23, 0, 0));

        AssertRechazada(consulta.RegistrarAtencion(Ahora), consulta, EstadoConsulta.Pendiente,
            "Solo se pueden registrar atenciones de consultas del año en curso.");
    }

    [Fact]
    public void Estado_NoTieneSetterPublico()
    {
        var setter = typeof(Consulta).GetProperty(nameof(Consulta.Estado))!.SetMethod;

        Assert.NotNull(setter);
        Assert.False(setter!.IsPublic);
    }
}
