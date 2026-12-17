namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;


using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class BloqueioDaComposicaoDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task TravarParaRetirada_ComposicaoEmMutacao_EsperaALiberacao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterParaMutacaoAsync(Repositorio(retida, TimeSpan.FromSeconds(15)), processo)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task bloqueio = Repositorio(espera, TimeSpan.FromSeconds(15)).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        await bloqueio.WaitAsync(TimeSpan.FromSeconds(15));
    }

    [Fact]
    public async Task ObterParaMutacao_BancaBloqueada_EsgotaAEspera()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(retida, TimeSpan.FromSeconds(15)).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Func<Task> obter = () => ObterParaMutacaoAsync(Repositorio(espera, RascunhosSemeadosParaTeste.EsperaCurta), processo);
        await obter.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
    }

    [Fact]
    public async Task ObterParaMutacao_BancaRetiradaDuranteAEspera_DevolveNulo()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(retida.Contexto, CenarioDeDesignacaoEmBanca.Banca(processo));
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<ComposicaoDaBanca?> obtencao = ObterParaMutacaoAsync(Repositorio(espera, TimeSpan.FromSeconds(15)), processo);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        (await obtencao.WaitAsync(TimeSpan.FromSeconds(15))).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaLeitura_BancaBloqueada_DevolveComposicaoSemEsperar()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(retida, TimeSpan.FromSeconds(15)).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await using TransacaoQueRetemBloqueios leitura = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        FaseCronograma fase = processo.CronogramaFases.Single();
        ComposicaoDaBanca? composicao = await Repositorio(leitura, RascunhosSemeadosParaTeste.EsperaCurta)
            .ObterParaLeituraAsync(processo.Id, fase.Id, null, CenarioDeDesignacaoEmBanca.Banca(processo), default).WaitAsync(TimeSpan.FromSeconds(5));
        composicao.Should().NotBeNull();
    }

    [Fact]
    public async Task ObterParaMutacao_ProcessoBloqueado_DevolveComposicaoSemEsperar()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await BloquearProcessoAsync(retida, processo.Id);
        await using TransacaoQueRetemBloqueios composicao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterParaMutacaoAsync(Repositorio(composicao, RascunhosSemeadosParaTeste.EsperaCurta), processo)).Should().NotBeNull();
        await retida.ConfirmarAsync();
        await using TransacaoQueRetemBloqueios verificacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await verificacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo.Id} FOR UPDATE NOWAIT");
        Func<Task> travarBanca = () => verificacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.bancas WHERE id = {CenarioDeDesignacaoEmBanca.Banca(processo)} FOR UPDATE NOWAIT");
        (await travarBanca.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
    }

    private static Task<int> BloquearProcessoAsync(TransacaoQueRetemBloqueios transacao, Guid identificador) =>
        transacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {identificador} FOR UPDATE");

}
