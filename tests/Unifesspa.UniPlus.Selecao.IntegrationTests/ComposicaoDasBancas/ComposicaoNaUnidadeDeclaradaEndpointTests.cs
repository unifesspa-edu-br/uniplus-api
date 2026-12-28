namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas.PedidosDaComposicao;

/// <summary>
/// As ações de compor a banca seguem a unidade que a etapa declara, do pedido à gravação. A mesma ação é pedida pelas outras
/// unidades antes de quem cuida da banca a praticar: a resposta é a de banca não encontrada e nada muda.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ComposicaoNaUnidadeDeclaradaEndpointTests(CascadingFixture fixture)
{
    public static TheoryData<string> AcoesDaComposicao => [.. Acoes];

    public static TheoryData<string> AcoesNaBancaDaFase => [Consultar, Incluir];

    [Theory(DisplayName = "Com a unidade declarada na etapa, só ela pratica a ação na banca da etapa")]
    [MemberData(nameof(AcoesDaComposicao))]
    public async Task Acao_EtapaComUnidadeDeclarada_SoNaDeclarada(string acao)
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        PedidoSobreABanca pedido = await DaAcaoAsync(processo, acao);

        await ConferirNaoEncontradaAsync(processo, pedido, UnidadesDeTeste.Ceps.OrigemId);
        await ConferirNaoEncontradaAsync(processo, pedido, Guid.CreateVersion7());
        await ConferirPraticadaAsync(processo, pedido, UnidadesDeTeste.Cga.OrigemId);
    }

    [Theory(DisplayName = "Sem unidade declarada na etapa, a ação continua com a unidade da fase")]
    [MemberData(nameof(AcoesDaComposicao))]
    public async Task Acao_EtapaSemUnidadeDeclarada_NaUnidadeDaFase(string acao)
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        PedidoSobreABanca pedido = await DaAcaoAsync(processo, acao);

        await ConferirNaoEncontradaAsync(processo, pedido, UnidadesDeTeste.Cga.OrigemId);
        await ConferirPraticadaAsync(processo, pedido, UnidadesDeTeste.Ceps.OrigemId);
    }

    [Theory(DisplayName = "A banca da própria fase segue a unidade da fase, mesmo com unidade declarada na etapa")]
    [MemberData(nameof(AcoesNaBancaDaFase))]
    public async Task Acao_BancaDaFase_NaUnidadeDaFase(string acao)
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);
        PedidoSobreABanca pedido = acao == Consultar
            ? ConsultaDa(processo.BancaDaFase)
            : InclusaoNa(processo.BancaDaFase, await processo.NovaPessoaNaPortariaAsync());

        await ConferirNaoEncontradaAsync(processo, pedido, UnidadesDeTeste.Cga.OrigemId);
        await ConferirPraticadaAsync(processo, pedido, UnidadesDeTeste.Ceps.OrigemId);
    }

    [Fact(DisplayName = "As designações feitas antes da declaração continuam iguais, inclusive as em montagem")]
    public async Task Declaracao_DesignacoesAnteriores_ContinuamIguais()
    {
        await using ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        DesignacaoNaBanca[] antes = await processo.DesignacoesAsync(processo.Heteroidentificacao);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);

        string composicao = await LerComposicaoAsync(processo, UnidadesDeTeste.Cga.OrigemId);
        DesignacaoNaBanca[] depois = await processo.DesignacoesAsync(processo.Heteroidentificacao);

        antes.Should().HaveCount(3);
        antes.Should().OnlyContain(d => composicao.Contains(d.Id.ToString(), StringComparison.Ordinal));
        depois.Select(Retrato).Should().Equal(antes.Select(Retrato));
    }

    private static (Guid, Guid?, Guid?, DateTimeOffset?, DateTimeOffset?) Retrato(DesignacaoNaBanca designacao) =>
        (designacao.Id, designacao.PortariaId, designacao.VersaoConfiguracaoId, designacao.DesignadaEm, designacao.RevogadaEm);

    private async Task<string> LerComposicaoAsync(ProcessoComUnidadeDasBancas processo, Guid unidade)
    {
        string conta = await NovaContaNaUnidadeAsync(fixture.Factory.Services, unidade);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo.ProcessoId, ConsultaDa(processo.Heteroidentificacao), conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);

        return await resposta.Content.ReadAsStringAsync();
    }

    private async Task ConferirNaoEncontradaAsync(ProcessoComUnidadeDasBancas processo, PedidoSobreABanca pedido, Guid unidade) =>
        (await ResponderAsync(processo, pedido, unidade)).Should().Be(HttpStatusCode.NotFound);

    private async Task ConferirPraticadaAsync(ProcessoComUnidadeDasBancas processo, PedidoSobreABanca pedido, Guid unidade) =>
        (await ResponderAsync(processo, pedido, unidade)).Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.NoContent);

    private async Task<HttpStatusCode> ResponderAsync(ProcessoComUnidadeDasBancas processo, PedidoSobreABanca pedido, Guid unidade)
    {
        string conta = await NovaContaNaUnidadeAsync(fixture.Factory.Services, unidade);
        using HttpClient cliente = fixture.Factory.CreateClient();

        return await SituacaoDaRespostaAsync(cliente, processo.ProcessoId, pedido, conta);
    }
}
