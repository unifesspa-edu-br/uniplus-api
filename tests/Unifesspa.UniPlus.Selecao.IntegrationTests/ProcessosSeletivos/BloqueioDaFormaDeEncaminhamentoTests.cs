namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class BloqueioDaFormaDeEncaminhamentoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Duas definições a partir da mesma leitura: a segunda espera a primeira e encontra a forma que ela gravou")]
    public async Task DefinicoesSimultaneas_ASegundaLeAFormaNova()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        FormaDeEncaminhamentoRepository repositorio = Formas(segunda, EsperaMaxima);
        await Formas(primeira, EsperaMaxima).TravarAsync(processo.Id, banca, default);
        Task espera = repositorio.TravarAsync(processo.Id, banca, default);
        await AguardarBloqueioAsync(fixture.ConnectionString, segunda.Contexto);

        await ApoioDasFormasDeEncaminhamento.DefinirAsync(primeira.Contexto, processo, FormaDeEncaminhamento.Automatica);
        await primeira.ConfirmarAsync();
        await espera.WaitAsync(EsperaMaxima);

        FormaEmVigor emVigor = (await repositorio.ObterEmVigorAsync(processo.Id, [banca], default))[banca];
        emVigor.Should().Be(new FormaEmVigor(FormaDeEncaminhamento.Automatica, 1));
        emVigor.ConferirRevisao(PrecondicaoIfMatch.DeTags([FormaEmVigor.SemDefinicao.ETag])).Error!.Code.Should().Be(FormaDeEncaminhamentoErrorCodes.Desatualizada);
    }

    [Fact(DisplayName = "A definição espera quem já bloqueou a banca para agir sobre ela")]
    public async Task Travar_BancaBloqueadaParaDecidir_Espera()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(retida, EsperaMaxima).TravarParaDecidirAsync(processo.Id, banca, default);
        await using TransacaoQueRetemBloqueios definicao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task espera = Formas(definicao, EsperaMaxima).TravarAsync(processo.Id, banca, default);
        await AguardarBloqueioAsync(fixture.ConnectionString, definicao.Contexto);
        await retida.ConfirmarAsync();

        await espera.WaitAsync(EsperaMaxima);
    }

    [Fact(DisplayName = "Esgotada a espera pela banca, a definição é interrompida")]
    public async Task Travar_EsperaEsgotada_Interrompe()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using TransacaoQueRetemBloqueios retida = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Formas(retida, EsperaMaxima).TravarAsync(processo.Id, banca, default);
        await using TransacaoQueRetemBloqueios definicao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Func<Task> travar = () => Formas(definicao, RascunhosSemeadosParaTeste.EsperaCurta).TravarAsync(processo.Id, banca, default);

        await travar.Should().ThrowAsync<EsperaPelaTravaEsgotadaException>();
    }

    private static FormaDeEncaminhamentoRepository Formas(TransacaoQueRetemBloqueios transacao, TimeSpan espera) =>
        ApoioDasFormasDeEncaminhamento.Repositorio(transacao.Contexto, espera);
}
