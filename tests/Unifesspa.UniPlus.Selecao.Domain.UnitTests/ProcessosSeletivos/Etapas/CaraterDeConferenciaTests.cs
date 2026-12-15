namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CaraterDeConferenciaTests
{
    [Fact]
    public void Conferencia_NaoPontuaNemElimina()
    {
        CaraterDaEtapa.Pontua(CaraterEtapa.Conferencia).Should().BeFalse();
        CaraterDaEtapa.Elimina(CaraterEtapa.Conferencia).Should().BeFalse();
    }

    [Fact]
    public void ValidarDeclarado_ConferenciaComPesoENota_AcumulaRecusas()
    {
        List<FieldError> erros = CaraterDaEtapa.ValidarDeclarado(CaraterEtapa.Conferencia, 1m, 1m);
        erros.Select(erro => erro.Error.Code).Should().Equal(
            "EtapaProcesso.PesoSemCaraterQuePontua", "EtapaProcesso.NotaMinimaSemCaraterQueElimina");
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void ValidarAdmitido_Conferencia_ConfereSinalizador(bool admitida, int quantidade)
    {
        CaraterDaEtapa.ValidarAdmitido(CaraterEtapa.Conferencia, false, false, "Conferência", admitida)
            .Should().HaveCount(quantidade);
    }

    [Fact]
    public void CriarComCaracteristicas_ApenasConferencia_CriaCopia()
    {
        Result<TipoEtapaSnapshot> resultado = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA", "Conferência", new(false, false, false, false, true));
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.AdmiteConferencia.Should().BeTrue();
    }

    [Fact]
    public void ComSinalizadores_ConferenciaRelida_AtualizaCopia()
    {
        TipoEtapaSnapshot original = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "TIPO", "Tipo", true, false, false, exigeCorrecaoIndependente: false).Value!;
        TipoEtapaSnapshot relido = original.ComSinalizadores(false, false, false, true);
        relido.AdmiteConferencia.Should().BeTrue();
        relido.OrigemId.Should().Be(original.OrigemId);
    }
}
