namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.RascunhosSemeadosParaTeste;

/// <summary>
/// A trava do cálculo da classificação, contra o Postgres real: ela não é de linha, e o limite de espera do banco também vale para ela.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TravasDoCalculoDaClassificacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory(DisplayName = "Com um cálculo em andamento, outro cálculo e a mudança de inscrição são recusados ao fim do limite, e a trava do processo sozinha não espera")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CalculoEmAndamento_EsperaEsgotada(bool outroCalculo)
    {
        ProcessoSeletivo processo = await SemearProcessoAsync(fixture, Guid.CreateVersion7());
        await using TransacaoQueRetemBloqueios calculo = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Processos(calculo).TravarParaCalcularAClassificacaoAsync(processo.Id);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Processos(espera).TravarParaLeituraAsync(processo.Id);

        Func<Task> travar = () => outroCalculo
            ? Processos(espera).TravarParaCalcularAClassificacaoAsync(processo.Id)
            : Processos(espera).TravarParaMudarAInscricaoAsync(processo.Id);

        (await travar.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>()).Which.InnerException
            .Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
    }

    [Theory(DisplayName = "Depois das duas travas, o limite de espera que a transação já tinha é devolvido")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Travas_DevolvemOLimiteQueATransacaoJaTinha(bool calculo)
    {
        ProcessoSeletivo processo = await SemearProcessoAsync(fixture, Guid.CreateVersion7());
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await transacao.DefinirLimiteDaEsperaAsync("5s");

        await (calculo
            ? Processos(transacao).TravarParaCalcularAClassificacaoAsync(processo.Id)
            : Processos(transacao).TravarParaMudarAInscricaoAsync(processo.Id));

        (await transacao.LimiteDaEsperaAsync()).Should().Be("5s");
    }

    [Fact(DisplayName = "O cálculo de um processo não faz esperar o de outro")]
    public async Task CalculosDeProcessosDiferentes_Convivem()
    {
        (ProcessoSeletivo primeiro, ProcessoSeletivo segundo) = (await SemearProcessoAsync(fixture, Guid.CreateVersion7()), await SemearProcessoAsync(fixture, Guid.CreateVersion7()));
        await using TransacaoQueRetemBloqueios calculo = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Processos(calculo).TravarParaCalcularAClassificacaoAsync(primeiro.Id);
        await using TransacaoQueRetemBloqueios outro = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Func<Task> calcular = () => Processos(outro).TravarParaCalcularAClassificacaoAsync(segundo.Id);

        await calcular.Should().NotThrowAsync();
    }

    private static ProcessoSeletivoRepository Processos(TransacaoQueRetemBloqueios transacao) =>
        new(transacao.Contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaCurta }));
}
