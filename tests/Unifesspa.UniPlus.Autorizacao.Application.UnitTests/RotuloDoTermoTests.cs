namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;

public sealed class RotuloDoTermoTests
{
    [Theory]
    [InlineData(TipoDoEventoDoHistoricoDaConcessao.TermoAceito)]
    [InlineData(TipoDoEventoDoHistoricoDaConcessao.PedidoDevolvidoPorTermoExigido)]
    public void Historico_EventoComTermo_MostraONomeOficial(TipoDoEventoDoHistoricoDaConcessao evento) =>
        CodigoComRotulo<TipoDoEventoDoHistoricoDaConcessao>.De(evento).Rotulo
            .Should().Contain("Termo de Confidencialidade e Responsabilidade");
}
