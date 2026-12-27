namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// O julgamento na banca que decide por ato individual, pela API: o titular em exercício propõe e decide com a permissão de julgar,
/// sem voto nem encerramento, e a decisão se grava sem votação.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisaoPorUmaSoPessoaEndpointTests(CascadingFixture fixture)
{
    internal static RegraDeDeliberacao UmaSoPessoaDecide() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: 3, Suplentes: 0, new(null, null, null, null, null),
        TemVicePresidente: true)).Value!;

    private static RegraDeDeliberacao UmaSoPessoaDecideComFaixa() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), Integrantes: null, Suplentes: 1, new(null, null, null, null, null), new(2, 3),
        TemVicePresidente: true)).Value!;

    [Fact(DisplayName = "O titular comum, sem a permissão de presidir, propõe e decide, e a decisão é gravada sem votação")]
    public async Task TitularComum_ProponeEDecide()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        DesignacaoNaBanca titular = await cenario.DesignarSoParaJulgarAsync();
        Guid proposta = await cenario.PropostaRegistradaAsync(titular);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);

        ExigirConsultaDeUmaSoPessoa(await LerAsync(cenario.ConsultarAsync(titular), HttpStatusCode.OK));
        await LerAsync(cenario.DecidirAsync(titular, proposta, motivo), HttpStatusCode.Created);

        DecisaoDeRecurso decisao = (await cenario.JulgamentoGravadoAsync()).Decisao!;
        (decisao.VotacaoId, decisao.PropostaId, decisao.Sentido, decisao.DecididaPorContaId)
            .Should().Be((null, proposta, SentidoDoMotivo.Desfavoravel, titular.Pessoa.ContaId));
        (await cenario.DecifrarAsync(decisao.Justificativa)).Should().Be(Justificativa);
    }

    [Fact(DisplayName = "O suplente não propõe nem decide enquanto não substitui um titular")]
    public async Task Suplente_SoDecideEmSubstituicao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, UmaSoPessoaDecide(), TipoMotivoDeDecisao.AnaliseDocumental);
        DesignacaoNaBanca suplente = await cenario.DesignarSoParaJulgarAsync(TitularidadeNaBanca.Suplente);
        Guid motivo = await cenario.EscolherMotivoAsync();
        await LerAsync(cenario.RegistrarPropostaAsync(suplente), HttpStatusCode.NotFound);

        await cenario.SubstituirOIntegranteAsync(suplente);

        Guid proposta = await cenario.PropostaRegistradaAsync(suplente);
        await LerAsync(cenario.DecidirAsync(suplente, proposta, motivo), HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Votar e encerrar são recusados porque não há votação, também na banca com faixa de integrantes")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VotarEEncerrar_Recusados(bool comFaixa)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, comFaixa ? UmaSoPessoaDecideComFaixa() : UmaSoPessoaDecide());
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Integrante);

        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Integrante, proposta, "FAVORAVEL"),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaSemVotacao);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.BancaSemVotacao);

        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    private static void ExigirConsultaDeUmaSoPessoa(JsonElement consulta)
    {
        consulta.GetProperty("decididoPorUmaPessoa").GetBoolean().Should().BeTrue();
        consulta.GetProperty("minhaParticipacao").GetProperty("conduz").GetBoolean().Should().BeTrue();
        consulta.GetProperty("votos").GetArrayLength().Should().Be(0);
    }
}
