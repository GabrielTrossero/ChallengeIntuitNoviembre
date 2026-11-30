using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class TransicionesEstadoConsultaTests
{
    [Theory]
    [InlineData(EstadoConsulta.Pendiente, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Pendiente, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Pendiente, EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Pendiente, EstadoConsulta.Inasistencia)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Inasistencia)]
    public void EsPermitida_TransicionValida_DevuelveTrue(EstadoConsulta desde, EstadoConsulta hacia)
    {
        Assert.True(TransicionesEstadoConsulta.EsPermitida(desde, hacia));
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente, EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Confirmado, EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Cancelado, EstadoConsulta.Confirmado)]
    [InlineData(EstadoConsulta.Atendido, EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Inasistencia, EstadoConsulta.Atendido)]
    public void EsPermitida_TransicionInvalida_DevuelveFalse(EstadoConsulta desde, EstadoConsulta hacia)
    {
        Assert.False(TransicionesEstadoConsulta.EsPermitida(desde, hacia));
    }

    [Theory]
    [InlineData(EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Inasistencia)]
    public void Siguientes_EstadoFinal_NoTieneTransiciones(EstadoConsulta estado)
    {
        Assert.Empty(TransicionesEstadoConsulta.Siguientes(estado));
    }
}
