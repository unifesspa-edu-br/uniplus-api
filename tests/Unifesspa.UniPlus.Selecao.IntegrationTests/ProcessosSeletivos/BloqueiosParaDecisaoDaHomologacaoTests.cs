namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class BloqueiosParaDecisaoDaHomologacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TravasDoProcesso_OperacoesConcorrentes_EsperamUmaPelaOutra(bool decisaoPrimeiro)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ProcessoSeletivoRepository primeiro = Processos(retida, EsperaMaxima);
        ProcessoSeletivoRepository segundo = Processos(espera, EsperaMaxima);
        if (decisaoPrimeiro)
            await primeiro.TravarSemImpedirLinhasFilhasAsync(processo.Id);
        else
            await primeiro.TravarAsync(processo.Id);
        Task bloqueio = decisaoPrimeiro ? segundo.TravarAsync(processo.Id) : segundo.TravarSemImpedirLinhasFilhasAsync(processo.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        await bloqueio.WaitAsync(EsperaMaxima);
    }

    [Theory(DisplayName = "O envio da inscrição e o cálculo da classificação esperam um pelo outro, em qualquer ordem")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TravasDoProcesso_EnvioECalculo_EsperamUmPeloOutro(bool envioPrimeiro)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Travar(retida, envioPrimeiro);

        Task bloqueio = Travar(espera, !envioPrimeiro);

        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        await bloqueio.WaitAsync(EsperaMaxima);

        Task Travar(TransacaoQueRetemBloqueios transacao, bool envio) => envio
            ? Processos(transacao, EsperaMaxima).TravarParaMudarAInscricaoAsync(processo.Id)
            : Processos(transacao, EsperaMaxima).TravarParaCalcularAClassificacaoAsync(processo.Id);
    }

    [Fact]
    public async Task TravarSemImpedirLinhasFilhas_ProcessoBloqueado_PermiteGravarPortaria()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Processos(retida, EsperaMaxima).TravarSemImpedirLinhasFilhasAsync(processo.Id);
        await using TransacaoQueRetemBloqueios gravacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(processo.Id, "PORTARIA DECISAO").Value!;
        await Repositorio(gravacao, EsperaMaxima).GarantirPortariaAsync(portaria, DateTimeOffset.UtcNow, default).WaitAsync(EsperaMaxima);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TravarParaDecidir_BancaEmAlteracao_EsperaALiberacao(bool retirada)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        if (retirada)
            await Repositorio(retida, EsperaMaxima).TravarParaRetiradaAsync([banca], default);
        else
            (await Repositorio(retida, EsperaMaxima).ObterParaAlterarDesignacoesESubstituicoesAsync(processo.Id, processo.CronogramaFases.Single().Id, null, banca, default)).Should().NotBeNull();
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task bloqueio = Repositorio(espera, EsperaMaxima).TravarParaDecidirAsync(processo.Id, banca, default);
        await AguardarBloqueioAsync(fixture.ConnectionString, espera.Contexto);
        await retida.ConfirmarAsync();
        await bloqueio.WaitAsync(EsperaMaxima);
    }

    [Fact]
    public async Task TravarParaDecidir_OutraDecisao_AdmiteBloqueioCompartilhado()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(primeira, EsperaMaxima).TravarParaDecidirAsync(processo.Id, banca, default);
        await Repositorio(segunda, RascunhosSemeadosParaTeste.EsperaCurta).TravarParaDecidirAsync(processo.Id, banca, default).WaitAsync(EsperaMaxima);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TravasParaDecisao_EsperaEsgotada_LancaExcecao(bool processoBloqueado)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios espera = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        if (processoBloqueado)
            await Processos(retida, EsperaMaxima).TravarAsync(processo.Id);
        else
            await Repositorio(retida, EsperaMaxima).TravarParaRetiradaAsync([banca], default);
        Func<Task> travar = () => processoBloqueado
            ? Processos(espera, RascunhosSemeadosParaTeste.EsperaCurta).TravarSemImpedirLinhasFilhasAsync(processo.Id)
            : Repositorio(espera, RascunhosSemeadosParaTeste.EsperaCurta).TravarParaDecidirAsync(processo.Id, banca, default);
        await travar.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
    }

    private static ProcessoSeletivoRepository Processos(TransacaoQueRetemBloqueios transacao, TimeSpan espera) =>
        new(transacao.Contexto, TimeProvider.System, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = espera }));
}
