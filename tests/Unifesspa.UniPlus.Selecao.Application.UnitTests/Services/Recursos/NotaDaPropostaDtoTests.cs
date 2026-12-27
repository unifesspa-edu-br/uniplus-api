namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class NotaDaPropostaDtoTests
{
    [Fact]
    public void ToString_ComNota_NaoMostraSeusDados()
    {
        NotaDaPropostaDto nota = new("2024", "AREA", 750, CodigoComRotulo<SituacaoDaProvaNoEnem>.De(SituacaoDaProvaNoEnem.Presente));

        nota.ToString().Should().Be(nameof(NotaDaPropostaDto));
    }
}
