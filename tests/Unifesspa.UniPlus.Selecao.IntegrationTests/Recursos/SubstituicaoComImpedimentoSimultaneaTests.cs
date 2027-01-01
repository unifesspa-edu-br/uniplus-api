namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SubstituicaoComImpedimentoSimultaneaTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VotarESubstituir_NasDuasOrdens_VotoValeESubstituicaoDeQuemAvaliouERecusada(bool votoPrimeiro)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CenarioDaVotacaoPelaApi.CriarAsync(fixture,
            materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        DesignacaoNaBanca substituta = await cenario.Processo.DesignarAsync(cenario.Banca, cenario.Processo.Presidencia.Pessoa with { },
            FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await ConcederAsync(cenario);
        await ConferirVotoESubstituicaoAsync(cenario, substituta, proposta, votoPrimeiro);
    }

    private async Task ConferirVotoESubstituicaoAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca substituta, Guid proposta, bool votoPrimeiro)
    {
        Func<Task<HttpResponseMessage>> voto = () => cenario.VotarAsync(cenario.Presidencia, proposta, "FAVORAVEL");
        Func<Task<HttpResponseMessage>> substituicao = () => RegistrarAsync(cenario, substituta);
        (HttpResponseMessage primeira, HttpResponseMessage segunda) = await EnviarNaOrdemAsync(cenario.Processo.ProcessoId, cenario.Banca.BancaId,
            votoPrimeiro ? voto : substituicao,
            votoPrimeiro ? substituicao : voto);
        using (primeira)
        using (segunda)
        {
            HttpResponseMessage votado = votoPrimeiro ? primeira : segunda;
            HttpResponseMessage recusada = votoPrimeiro ? segunda : primeira;
            votado.StatusCode.Should().Be(HttpStatusCode.Created, await votado.Content.ReadAsStringAsync());
            recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await recusada.Content.ReadAsStringAsync());
            (await recusada.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.banca.substituicao_nao_permitida");
        }
        (await cenario.PropostaGravadaAsync()).Votos.Should().ContainSingle();
        (await cenario.Processo.SubstituicoesDaBancaAsync(cenario.Banca.BancaId)).Should().Be(0);
    }

    [Fact]
    public async Task IndicarESubstituir_IndicacaoPrimeiro_RecusaASubstituicao()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture, impedeQuemAvaliou: true);
        (DesignacaoNaBanca titular, DesignacaoNaBanca suplente, string conta) = await PrepararIndicacaoAsync(cenario);
        (HttpResponseMessage indicacao, HttpResponseMessage substituicao) = await EnviarNaOrdemAsync(cenario.ProcessoId, cenario.BancaId,
            () => cenario.IndicarAsync(cenario.BancaId), () => cenario.RegistrarSubstituicaoAsync(titular, suplente, conta));
        using (indicacao)
        using (substituicao)
        {
            indicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await indicacao.Content.ReadAsStringAsync());
            await ExigirRecusaAsync(substituicao, "uniplus.selecao.banca.substituicao_nao_permitida");
        }
        (await cenario.Processo.SubstituicoesDaBancaAsync(cenario.BancaId)).Should().Be(0);
    }

    [Fact]
    public async Task IndicarESubstituir_SubstituicaoPrimeiro_NaoEncaminhaParaEssaBanca()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture, impedeQuemAvaliou: true);
        (DesignacaoNaBanca titular, DesignacaoNaBanca suplente, string conta) = await PrepararIndicacaoAsync(cenario);
        (HttpResponseMessage substituicao, HttpResponseMessage indicacao) = await EnviarNaOrdemAsync(cenario.ProcessoId, cenario.BancaId,
            () => cenario.RegistrarSubstituicaoAsync(titular, suplente, conta), () => cenario.IndicarAsync(cenario.BancaId));
        using (substituicao)
        using (indicacao)
        {
            substituicao.StatusCode.Should().Be(HttpStatusCode.Created, await substituicao.Content.ReadAsStringAsync());
            await ExigirRecusaAsync(indicacao, "uniplus.selecao.recurso.banca_nao_apta");
        }
        (await cenario.GravadoAsync()).Encaminhamentos.Should().BeEmpty();
    }

    private static async Task<(DesignacaoNaBanca, DesignacaoNaBanca, string)> PrepararIndicacaoAsync(RecursoSemBancaPeloEndpoint cenario)
    {
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        DesignacaoNaBanca suplente = await cenario.Processo.DesignarAsync(cenario.Banca, cenario.Processo.Presidencia.Pessoa with { },
            FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        return (await cenario.IntegranteAsync(), suplente, await cenario.ContaComAsync(PermissaoSelecao.BancasDesignar));
    }

    private static async Task ExigirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(codigo);
    }

    private async Task<(HttpResponseMessage, HttpResponseMessage)> EnviarNaOrdemAsync(Guid processoId, Guid bancaId,
        Func<Task<HttpResponseMessage>> primeiro, Func<Task<HttpResponseMessage>> segundo)
    {
        await using TransacaoQueRetemBloqueios bloqueio = await TransacaoQueRetemBloqueios.IniciarAsync(
            CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString));
        await ApoioDoBloqueioDaBanca.Repositorio(bloqueio, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .TravarParaEncaminharAsync(processoId, [bancaId], default);
        int pid = ApoioDoBloqueioDaBanca.PidDoBackend(bloqueio.Contexto);
        Task<HttpResponseMessage> primeira = primeiro();
        await DisputaPelaRotaDeTeste.AguardarParadosAsync(fixture, pid, 1);
        Task<HttpResponseMessage> segunda = segundo();
        await DisputaPelaRotaDeTeste.AguardarParadosAsync(fixture, pid, 2);
        await bloqueio.ConfirmarAsync();
        await Task.WhenAll(primeira, segunda).WaitAsync(ApoioDoBloqueioDaBanca.EsperaMaxima);
        return (await primeira, await segunda);
    }

    private Task<Guid> ConcederAsync(CenarioDaVotacaoPelaApi cenario) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, cenario.Presidencia.Pessoa.ContaId, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.BancasDesignar.Codigo);

    private static Task<HttpResponseMessage> RegistrarAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca substituta) =>
        cenario.EnviarAsync(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{cenario.Banca.BancaId}/substituicoes",
            cenario.Presidencia, new
            {
                designacaoSubstituidaId = cenario.Integrante.Id,
                designacaoSubstitutaId = substituta.Id,
                inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
                fim = DateTimeOffset.UtcNow.AddHours(1),
                motivo = "Motivo fictício"
            });
}
