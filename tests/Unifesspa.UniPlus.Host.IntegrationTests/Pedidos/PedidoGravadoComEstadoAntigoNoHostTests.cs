namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

/// <summary>
/// A aprovação recusa o pedido gravado em estado que a criação atual não produz, e nada é registrado: o pedido com o termo
/// fixado e sem aceite, já aguardando o gestor, e o pedido de Representante com prazo, já aguardando a proteção de dados.
/// O estado é gravado por SQL sobre um pedido criado pelo caminho real.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PedidoGravadoComEstadoAntigoNoHostTests : TermoNoHostTestBase
{

    // O pedido aguardando o gestor já tem a pessoa beneficiária identificada, e o banco recusa o estado sem ela: o estado antigo
    // é gravado com a identidade do beneficiário do pedido, como o aceite do beneficiário a gravaria.
    private const string MudarSituacao =
        "UPDATE autorizacao.pedidos_de_concessao SET situacao = {0}, beneficiario_emissor = solicitante_emissor, "
        + "beneficiario_conta_id = {2}, beneficiario_nome = {3}, beneficiario_email = {4} WHERE id = {1}";
    private const string GravarPrazo = "UPDATE autorizacao.pedidos_de_concessao SET valida_ate = now() + interval '3 months' WHERE id = {0}";

    public PedidoGravadoComEstadoAntigoNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "Pedido com termo fixado e sem aceite, gravado como aguardando o gestor, tem a aprovação recusada sem decisão nova")]
    public async Task TermoSemAceite_AprovacaoRecusada()
    {
        (Guid perfil, Guid unidade) = await CenarioAsync();
        using HttpClient betina = Cliente(Betina);
        using HttpClient diogo = await ClienteComPermissoesAsync(Diogo, AprovarFuncional);
        Guid id = await CriarAsync(betina, perfil, unidade, Leandro);
        (await SituacaoAsync(betina, id)).Should().Be("AGUARDANDO_BENEFICIARIO");
        await ExecutarSqlAsync(MudarSituacao, "AGUARDANDO_GESTOR", id, Leandro.ContaId.ToString(), Leandro.Nome, Leandro.Email);

        await ConferirRecusaAsync(await EnviarAsync(diogo, HttpMethod.Post, $"{Rota}/{id}/aprovacoes"), HttpStatusCode.UnprocessableEntity, "situacao_invalida");

        PedidoDeConcessao relido = await LerPedidoAsync(id);
        relido.Termo.Should().NotBeNull();
        relido.AceiteDoTermoDeConfidencialidade.Should().BeNull();
        relido.Decisoes.Should().BeEmpty();
        (await SituacaoAsync(diogo, id)).Should().Be("AGUARDANDO_GESTOR");
    }

    [Fact(DisplayName = "Pedido de Representante com prazo gravado, na segunda etapa, tem a aprovação recusada sem decisão nova")]
    public async Task RepresentanteComPrazo_SegundaEtapaRecusada()
    {
        await SemearConcessaoAsync(Marlene, PerfisDeSistema.RepresentanteDoControladorId, EscopoDaConcessao.DaInstituicao());
        using HttpClient diogo = await ClienteComPermissoesAsync(Diogo, AprovarFuncional);
        Guid id = await DesignacaoAceitaAsync(Leandro);
        (await EnviarAsync(diogo, HttpMethod.Post, $"{Rota}/{id}/aprovacoes")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SituacaoAsync(diogo, id)).Should().Be("AGUARDANDO_PROTECAO_DE_DADOS");
        await ExecutarSqlAsync(GravarPrazo, id);

        await ConferirRecusaAsync(await EnviarAsync(Cliente(Marlene), HttpMethod.Post, $"{Rota}/{id}/aprovacoes"), HttpStatusCode.UnprocessableEntity, "validade_invalida");

        JsonElement pedido = await LerAsync(diogo, $"{Rota}/{id}");
        pedido.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("AGUARDANDO_PROTECAO_DE_DADOS");
        pedido.GetProperty("decisoes").GetArrayLength().Should().Be(1);
        pedido.GetProperty("validaAte").ValueKind.Should().NotBe(JsonValueKind.Null);
        (await ConcessoesAsync(Leandro, PerfisDeSistema.RepresentanteDoControladorId)).Should().BeEmpty();
    }

    // O pedido de Betina para a designação de Representante, com o documento verificado e aceito pelo beneficiário.
    private async Task<Guid> DesignacaoAceitaAsync(Persona beneficiario)
    {
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, PerfisDeSistema.RepresentanteDoControladorId, null, beneficiario);
        await AnexarVerificadoAsync(betina, id);
        using HttpClient aceitante = Cliente(beneficiario);
        (await AceitarAsync(aceitante, id)).StatusCode.Should().Be(HttpStatusCode.OK);

        return id;
    }

    private async Task<PedidoDeConcessao> LerPedidoAsync(Guid pedidoId)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IPedidoDeConcessaoRepository>().ObterParaLeituraAsync(pedidoId))!;
    }
}
