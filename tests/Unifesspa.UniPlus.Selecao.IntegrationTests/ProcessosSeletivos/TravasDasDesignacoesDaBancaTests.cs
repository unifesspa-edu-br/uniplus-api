namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class TravasDasDesignacoesDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Obter_TravaIncompativel_EsperaAConfirmacao(bool primeiraExclusiva, bool segundaExclusiva)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterAsync(primeira, processo, primeiraExclusiva)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<ComposicaoDaBanca?> espera = ObterAsync(segunda, processo, segundaExclusiva);
        await AguardarBloqueioAsync(fixture.ConnectionString, segunda.Contexto);
        await primeira.ConfirmarAsync();
        (await espera.WaitAsync(EsperaMaxima)).Should().NotBeNull();
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_DuasTransacoes_AmbasCompletam()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterAsync(primeira, processo, false)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterAsync(segunda, processo, false).WaitAsync(TimeSpan.FromSeconds(5))).Should().NotBeNull();
    }

    private static Task<ComposicaoDaBanca?> ObterAsync(TransacaoQueRetemBloqueios transacao, ProcessoSeletivo processo, bool exclusiva)
    {
        ComposicaoDaBancaRepository repositorio = Repositorio(transacao, EsperaMaxima);
        return exclusiva
            ? repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(processo.Id, processo.CronogramaFases.Single().Id, null, CenarioDeDesignacaoEmBanca.Banca(processo), default)
            : ObterParaAlterarComposicaoEmMontagemAsync(repositorio, processo);
    }
}
