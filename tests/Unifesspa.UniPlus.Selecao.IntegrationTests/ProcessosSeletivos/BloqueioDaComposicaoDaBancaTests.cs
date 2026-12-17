namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;


using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class BloqueioDaComposicaoDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task TravarParaRetirada_ComposicaoEmMutacao_EsperaALiberacao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterParaAlterarComposicaoEmMontagemAsync(Repositorio(retida, EsperaMaxima), processo)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task bloqueio = Repositorio(espera, EsperaMaxima).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        await bloqueio.WaitAsync(EsperaMaxima);
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_BancaBloqueada_EsgotaAEspera()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(retida, EsperaMaxima).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Func<Task> obter = () => ObterParaAlterarComposicaoEmMontagemAsync(Repositorio(espera, RascunhosSemeadosParaTeste.EsperaCurta), processo);
        await obter.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_BancaRetiradaDuranteAEspera_DevolveNulo()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await CenarioDeDesignacaoEmBanca.RetirarBancaAsync(retida.Contexto, CenarioDeDesignacaoEmBanca.Banca(processo));
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<ComposicaoDaBanca?> obtencao = ObterParaAlterarComposicaoEmMontagemAsync(Repositorio(espera, EsperaMaxima), processo);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        (await obtencao.WaitAsync(EsperaMaxima)).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaLeitura_BancaBloqueada_DevolveComposicaoSemEsperar()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(retida, EsperaMaxima).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await using TransacaoQueRetemBloqueios leitura = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        FaseCronograma fase = processo.CronogramaFases.Single();
        ComposicaoDaBanca? composicao = await Repositorio(leitura, RascunhosSemeadosParaTeste.EsperaCurta)
            .ObterParaLeituraAsync(processo.Id, fase.Id, null, CenarioDeDesignacaoEmBanca.Banca(processo), default).WaitAsync(TimeSpan.FromSeconds(5));
        composicao.Should().NotBeNull();
    }

    [Fact]
    public async Task ObterParaAlterarComposicaoEmMontagem_ProcessoBloqueado_DevolveComposicaoSemEsperar()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await BloquearProcessoAsync(retida, processo.Id);
        await using TransacaoQueRetemBloqueios composicao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterParaAlterarComposicaoEmMontagemAsync(Repositorio(composicao, RascunhosSemeadosParaTeste.EsperaCurta), processo)).Should().NotBeNull();
        await retida.ConfirmarAsync();
        await using TransacaoQueRetemBloqueios verificacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await verificacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo.Id} FOR UPDATE NOWAIT");
        Func<Task> travarBanca = () => verificacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.bancas WHERE id = {CenarioDeDesignacaoEmBanca.Banca(processo)} FOR UPDATE NOWAIT");
        (await travarBanca.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
    }

    [Fact]
    public async Task Retificacao_ProcessoBloqueado_PortariaGravaERetiradaEsperaABanca()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retificacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await retificacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {processo.Id} FOR NO KEY UPDATE");
        await using TransacaoQueRetemBloqueios gravacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ComposicaoDaBancaRepository repositorio = Repositorio(gravacao, EsperaMaxima);
        (await repositorio.ObterParaAlterarDesignacoesESubstituicoesAsync(processo.Id, processo.CronogramaFases.Single().Id, null,
            CenarioDeDesignacaoEmBanca.Banca(processo), default).WaitAsync(EsperaMaxima)).Should().NotBeNull();
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(processo.Id, "PORTARIA RETIFICACAO").Value!;
        await repositorio.GarantirPortariaAsync(portaria, DateTimeOffset.UtcNow, default).WaitAsync(EsperaMaxima);
        Task espera = Repositorio(retificacao, EsperaMaxima).TravarParaRetiradaAsync([CenarioDeDesignacaoEmBanca.Banca(processo)], default);
        await AguardarBloqueioAsync(fixture.ConnectionString, retificacao.Contexto);
        await gravacao.ConfirmarAsync();
        await espera.WaitAsync(EsperaMaxima);
        await retificacao.ConfirmarAsync();
    }

    private static Task<int> BloquearProcessoAsync(TransacaoQueRetemBloqueios transacao, Guid identificador) =>
        transacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {identificador} FOR UPDATE");

}
