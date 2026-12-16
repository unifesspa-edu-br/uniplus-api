namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

public sealed class BloqueioDaComposicaoDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Travar_ProcessoComComposicaoEmMutacao_EsperaALiberacao()
    {
        ProcessoSeletivo processo = await SemearProcessoAsync();
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ObterParaMutacaoAsync(Repositorio(retida, TimeSpan.FromSeconds(15)), processo)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ProcessoSeletivoRepository repositorio = new(espera.Contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = RascunhosSemeadosParaTeste.EsperaCurta }));
        Func<Task> travar = () => repositorio.TravarAsync(processo.Id);
        await travar.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
        await retida.ConfirmarAsync();
        await using TransacaoQueRetemBloqueios novaTentativa = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ProcessoSeletivoRepository repositorioDaNovaTentativa = new(novaTentativa.Contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = TimeSpan.FromSeconds(15) }));
        await repositorioDaNovaTentativa.TravarAsync(processo.Id);
    }

    [Fact]
    public async Task ObterParaMutacao_ProcessoBloqueado_EsgotaAEspera()
    {
        ProcessoSeletivo processo = await SemearProcessoAsync();
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await BloquearProcessoAsync(retida, processo.Id);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ComposicaoDaBancaRepository repositorio = Repositorio(espera, RascunhosSemeadosParaTeste.EsperaCurta);

        Func<Task> obter = () => ObterParaMutacaoAsync(repositorio, processo);

        await obter.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
    }

    [Fact]
    public async Task ObterParaMutacao_BancaRetiradaDuranteAEspera_DevolveNulo()
    {
        ProcessoSeletivo processo = await SemearProcessoAsync();
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await BloquearProcessoAsync(retida, processo.Id);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<ComposicaoDaBanca?> obtencao = ObterParaMutacaoAsync(Repositorio(espera, TimeSpan.FromSeconds(15)), processo);
        await AguardarBloqueioAsync(((NpgsqlConnection)espera.Contexto.Database.GetDbConnection()).ProcessID);
        await RetirarBancaAsync(retida, processo);
        await retida.ConfirmarAsync();

        (await obtencao.WaitAsync(TimeSpan.FromSeconds(15))).Should().BeNull();
    }

    [Fact]
    public async Task ObterParaLeitura_ProcessoBloqueado_DevolveComposicaoSemEsperar()
    {
        ProcessoSeletivo processo = await SemearProcessoAsync();
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await BloquearProcessoAsync(retida, processo.Id);
        await using TransacaoQueRetemBloqueios leitura = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        FaseCronograma fase = processo.CronogramaFases.Single();

        ComposicaoDaBanca? composicao = await Repositorio(leitura, RascunhosSemeadosParaTeste.EsperaCurta)
            .ObterParaLeituraAsync(processo.Id, fase.Id, null, fase.BancasRequeridas.Single().Id, default).WaitAsync(TimeSpan.FromSeconds(5));

        composicao.Should().NotBeNull();
    }

    private async Task<ProcessoSeletivo> SemearProcessoAsync()
    {
        Guid identificador = await new CenarioIdentidadeDasBancas(fixture).GravarAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await CenarioIdentidadeDasBancas.CarregarAsync(contexto, identificador);
    }

    private static Task<int> BloquearProcessoAsync(TransacaoQueRetemBloqueios transacao, Guid identificador) =>
        transacao.Contexto.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM selecao.processos_seletivos WHERE id = {identificador} FOR UPDATE");

    private static async Task RetirarBancaAsync(TransacaoQueRetemBloqueios transacao, ProcessoSeletivo processo)
    {
        Guid banca = processo.CronogramaFases.Single().BancasRequeridas.Single().Id;
        await transacao.Contexto.Set<IdentidadeDaBanca>().Where(identidade => identidade.Id == banca).ExecuteUpdateAsync(
            alteracao => alteracao.SetProperty(identidade => identidade.RetiradaNaVersao, 1));
        await transacao.Contexto.Set<BancaRequerida>().Where(declarada => declarada.Id == banca).ExecuteDeleteAsync();
    }

    private static Task<ComposicaoDaBanca?> ObterParaMutacaoAsync(ComposicaoDaBancaRepository repositorio, ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases.Single();
        return repositorio.ObterParaMutacaoAsync(processo.Id, fase.Id, null, fase.BancasRequeridas.Single().Id, default);
    }

    private static ComposicaoDaBancaRepository Repositorio(TransacaoQueRetemBloqueios transacao, TimeSpan espera) =>
        new(transacao.Contexto, Substitute.For<IUniPlusEncryptionService>(),
            new ProcessoSeletivoRepository(transacao.Contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = espera })));

    private async Task AguardarBloqueioAsync(int identificadorDaSessao)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT wait_event_type = 'Lock' FROM pg_stat_activity WHERE pid = @identificador", conexao);
        comando.Parameters.AddWithValue("identificador", identificadorDaSessao);
        using CancellationTokenSource limite = new(TimeSpan.FromSeconds(10));
        while (await comando.ExecuteScalarAsync(limite.Token) is not true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(25), limite.Token);
        }
    }
}
