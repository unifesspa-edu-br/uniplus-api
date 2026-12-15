namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class PreAnaliseNaFaseDoCronogramaTests
{
    private static (CenarioDoCronogramaDeFases Cenario, FaseCronogramaInput Entrada) Preparar()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        cenario.Relogio = relogio;
        return (cenario, cenario.CadastrarFase(TipoFaseDoResultadoFinal()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("conferencia_1")]
    public async Task Handle_ChaveOpcional_GravaEProjeta(string? chave)
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput entrada) = Preparar();
        Result resultado = await cenario.DefinirFasesAsync(entrada with { EtapaDePreAnaliseChave = chave });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        fase.EtapaDePreAnaliseChave.Should().Be(chave);
        ApoioDaProjecaoDasBancas.ProjetarFase(fase, QuantidadesDeTeste.Nenhuma).EtapaDePreAnaliseChave.Should().Be(chave);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Invalida")]
    [InlineData("conferencia__1")]
    public async Task Handle_ChaveInvalida_RecusaNoCampo(string chave)
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput entrada) = Preparar();
        Result resultado = await cenario.DefinirFasesAsync(entrada with { EtapaDePreAnaliseChave = chave });
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("fases[0].etapaDePreAnaliseChave");
        erro.Error.Code.Should().Be(ChaveLocal.CodigoDeErro);
    }

    [Theory]
    [InlineData("conferencia_1")]
    [InlineData("outra_conferencia")]
    [InlineData(null)]
    public async Task Handle_SubstituicaoIntegral_AtualizaMesmaFase(string? proxima)
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput entrada) = Preparar();
        await cenario.DefinirFasesAceitasAsync(entrada with { EtapaDePreAnaliseChave = "conferencia_1" });
        Guid id = cenario.Processo.CronogramaFases.Single().Id;
        await cenario.DefinirFasesAceitasAsync(entrada with { EtapaDePreAnaliseChave = proxima });
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        fase.Id.Should().Be(id);
        fase.EtapaDePreAnaliseChave.Should().Be(proxima);
    }
}
