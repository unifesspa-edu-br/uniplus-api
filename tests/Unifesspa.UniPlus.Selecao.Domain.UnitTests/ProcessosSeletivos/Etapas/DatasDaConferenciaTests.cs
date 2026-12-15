namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DatasDaConferenciaTests
{
    private static readonly DateTimeOffset Data = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void RecusaDasDatas_Conferencia_ConfereCadaExtremo(bool inicio, bool fim, bool recusada)
    {
        FieldError? recusa = CaraterDaEtapa.RecusaDasDatas(CaraterEtapa.Conferencia, new(inicio ? Data : null, fim ? Data : null));
        (recusa is not null).Should().Be(recusada);
        if (recusa is not null)
        {
            recusa.Error.Code.Should().Be(EtapaProcessoErrorCodes.ConferenciaComDatas);
            recusa.Error.Message.Should().Be("Retire as datas da etapa. O prazo vem dos formulários cujos dados ela confere.");
        }
    }

    [Theory]
    [InlineData(CaraterEtapa.Classificatoria)]
    [InlineData(CaraterEtapa.Eliminatoria)]
    [InlineData(CaraterEtapa.Ambas)]
    public void RecusaDasDatas_OutroCarater_Aceita(CaraterEtapa carater) =>
        CaraterDaEtapa.RecusaDasDatas(carater, new(Data, Data)).Should().BeNull();

    [Fact]
    public void Declarar_ConferenciaComPesoNotaEDatas_AcumulaNaOrdem()
    {
        EtapaDeclarada etapa = EtapaDeclarada.Declarar(Guid.CreateVersion7(), Identificacao(),
            new(new(1m, 1m, null, null, null, null, null), [], null), new(Data, Data),
            new([], [], []), []);
        etapa.Recusas.Select(e => e.Error.Code).Should().Equal(
            "EtapaProcesso.PesoSemCaraterQuePontua", "EtapaProcesso.NotaMinimaSemCaraterQueElimina",
            EtapaProcessoErrorCodes.ConferenciaComDatas);
    }

    [Fact]
    public void DefinirPeriodo_ConferenciaComData_RecusaSemAlterarPeriodo()
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!, Identificacao(),
            new(null, null, null, null, null, null, null)).Value!;
        Result resultado = etapa.DefinirPeriodo(Data, null);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(EtapaProcessoErrorCodes.ConferenciaComDatas);
        etapa.Inicio.Should().BeNull();
    }

    [Fact]
    public void AtualizarDados_AlteraParaConferenciaComData_RecusaSemAlterarCarater()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "TIPO", "Tipo", new(true, false, false, false, true)).Value!;
        IdentificacaoDaEtapa original = new("Etapa", CaraterEtapa.Classificatoria, tipo, 1, null);
        DeclaracaoDaAvaliacaoDaEtapa avaliacao = new(null, null, null, null, null, null, null);
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!, original, avaliacao).Value!;
        etapa.DefinirPeriodo(Data, null).IsSuccess.Should().BeTrue();
        Result resultado = etapa.AtualizarDados(new("Etapa", CaraterEtapa.Conferencia, tipo, 1, null), avaliacao);
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(EtapaProcessoErrorCodes.ConferenciaComDatas);
        etapa.Carater.Should().Be(CaraterEtapa.Classificatoria);
    }

    private static IdentificacaoDaEtapa Identificacao() => new("Conferência", CaraterEtapa.Conferencia,
        TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA", "Conferência", new(false, false, false, false, true)).Value!, 1, null);
}
