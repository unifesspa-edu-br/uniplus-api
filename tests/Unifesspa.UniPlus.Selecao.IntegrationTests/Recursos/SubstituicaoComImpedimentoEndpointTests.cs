namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class SubstituicaoComImpedimentoEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Registrar_QuemAvaliouRecursoPendente_Recusa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarCenarioAsync();
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        DesignacaoNaBanca impedida = await cenario.Processo.DesignarAsync(cenario.Banca, cenario.Processo.Presidencia.Pessoa with { },
            FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        DesignacaoNaBanca permitida = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await ConcederAsync(cenario);
        await ConferirSubstituicaoAsync(cenario, impedida, permitida);
    }

    private static async Task ConferirSubstituicaoAsync(CenarioDaVotacaoPelaApi cenario,
        DesignacaoNaBanca impedida, DesignacaoNaBanca permitida)
    {
        using HttpResponseMessage recusa = await RegistrarAsync(cenario, impedida);
        await ConferirRecusaAsync(cenario, impedida, recusa);
        (await cenario.Processo.SubstituicoesDaBancaAsync(cenario.Banca.BancaId)).Should().Be(0);
        using HttpResponseMessage aceita = await RegistrarAsync(cenario, permitida);
        aceita.StatusCode.Should().Be(HttpStatusCode.Created, await aceita.Content.ReadAsStringAsync());
        (await cenario.Processo.SubstituicoesDaBancaAsync(cenario.Banca.BancaId)).Should().Be(1);
    }

    [Fact]
    public async Task AnteciparFim_TitularAvaliou_EncerraESeguinteVotoRecusado()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarCenarioAsync();
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        DesignacaoNaBanca titular = await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        SubstituicaoNaBanca substituicao = await cenario.Processo.SubstituirAsync(titular, suplente,
            PeriodoDaSubstituicao.Criar(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1)));
        await ConcederAsync(cenario);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, titular.Pessoa.ContaId,
            UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.RecursosJulgar.Codigo);
        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        await AnteciparEConferirAsync(cenario, titular, substituicao, proposta);
    }

    private static async Task AnteciparEConferirAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca titular,
        SubstituicaoNaBanca substituicao, Guid proposta)
    {
        using HttpResponseMessage resposta = await cenario.EnviarAsync(HttpMethod.Post,
            $"{RotaDaBanca(cenario)}/substituicoes/{substituicao.Id}/antecipacao-do-fim", cenario.Presidencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ExigirRecusaAsync(cenario.VotarAsync(titular, proposta, "FAVORAVEL"), HttpStatusCode.NotFound,
            "uniplus.selecao.processo_seletivo.nao_encontrado");
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact]
    public async Task RevogarSuplente_TitularAvaliou_BancaInteiraNaoVota()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarCenarioAsync();
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        DesignacaoNaBanca titular = await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(titular, suplente);
        await ConcederAsync(cenario);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, titular.Pessoa.ContaId,
            UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.RecursosJulgar.Codigo);
        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        await RevogarEConferirAsync(cenario, titular, suplente, proposta);
    }

    private static async Task RevogarEConferirAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca titular,
        DesignacaoNaBanca suplente, Guid proposta)
    {
        using HttpResponseMessage resposta = await cenario.EnviarAsync(HttpMethod.Post,
            $"{RotaDaBanca(cenario)}/designacoes/{suplente.Id}/revogacao", cenario.Presidencia);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        foreach (DesignacaoNaBanca integrante in new[] { titular, cenario.Presidencia, cenario.Vice, cenario.Integrante })
        {
            await ExigirRecusaAsync(cenario.VotarAsync(integrante, proposta, "FAVORAVEL"), HttpStatusCode.NotFound,
                "uniplus.selecao.processo_seletivo.nao_encontrado");
        }
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    private Task<CenarioDaVotacaoPelaApi> CriarCenarioAsync() => CriarAsync(fixture,
        materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);

    private Task<Guid> ConcederAsync(CenarioDaVotacaoPelaApi cenario) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, cenario.Presidencia.Pessoa.ContaId, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.BancasDesignar.Codigo);

    private static string RotaDaBanca(CenarioDaVotacaoPelaApi cenario) =>
        $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{cenario.Banca.BancaId}";

    private static Task<HttpResponseMessage> RegistrarAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca substituta) =>
        cenario.EnviarAsync(HttpMethod.Post, $"{RotaDaBanca(cenario)}/substituicoes", cenario.Presidencia, new
        {
            designacaoSubstituidaId = cenario.Integrante.Id,
            designacaoSubstitutaId = substituta.Id,
            inicio = DateTimeOffset.UtcNow.AddMinutes(-1),
            fim = DateTimeOffset.UtcNow.AddHours(1),
            motivo = "Motivo fictício"
        });

    private static async Task ConferirRecusaAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca impedida, HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.banca.substituicao_nao_permitida")
            .And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond).And.NotContain(impedida.Pessoa.ContaId)
            .And.NotContain(cenario.Julgamento.Id.ToString()).And.NotContain(cenario.Julgamento.InscricaoId.ToString())
            .And.NotContain("avaliacao").And.NotContain("avaliação");
    }
}
