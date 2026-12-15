namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CopiaDaConferenciaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void De_TipoDoCadastro_CopiaSinalizador(bool admiteConferencia)
    {
        AvaliacaoDasEtapasView avaliacao = new(true, false, false, false, [], admiteConferencia);
        TipoEtapaView tipo = new(Guid.CreateVersion7(), "TIPO", "Tipo", null, avaliacao);
        Result<TipoEtapaSnapshot> copia = CopiaDoTipoDeEtapa.De(tipo);
        copia.IsSuccess.Should().BeTrue();
        copia.Value!.AdmiteConferencia.Should().Be(admiteConferencia);
    }
}
