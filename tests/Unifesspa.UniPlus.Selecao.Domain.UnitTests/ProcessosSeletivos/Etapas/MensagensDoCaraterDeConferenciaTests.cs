namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

public sealed class MensagensDoCaraterDeConferenciaTests
{
    [Fact]
    public void ValidarDeclarado_ConferenciaComPesoENota_DescreveAsDuasRecusasNaOrdem()
    {
        List<FieldError> erros = CaraterDaEtapa.ValidarDeclarado(CaraterEtapa.Conferencia, 1m, 0m);

        erros.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("peso", "EtapaProcesso.PesoSemCaraterQuePontua", "A etapa de conferência não recebe nota e não pode ter peso. Retire o peso informado."),
            ("notaMinima", "EtapaProcesso.NotaMinimaSemCaraterQueElimina", "A etapa de conferência não elimina candidatos e não pode exigir nota mínima. Retire a nota mínima informada."));
    }

    [Fact]
    public void ValidarDeclarado_ConferenciaSemPesoENota_Aceita()
    {
        CaraterDaEtapa.ValidarDeclarado(CaraterEtapa.Conferencia, null, null).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 0, "EtapaProcesso.PesoInvalido", "EtapaProcesso.NotaMinimaSemCaraterQueElimina")]
    [InlineData(-1, -1, "EtapaProcesso.PesoInvalido", "EtapaProcesso.NotaMinimaInvalida")]
    public void ValidarDeclarado_ConferenciaNosLimites_RecusaNaOrdem(int peso, int nota, string erroPeso, string erroNota)
    {
        CaraterDaEtapa.ValidarDeclarado(CaraterEtapa.Conferencia, peso, nota)
            .Select(erro => erro.Error.Code).Should().Equal(erroPeso, erroNota);
    }
}
