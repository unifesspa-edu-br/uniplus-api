namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ComparacaoDaAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoTipoDeAtoTests(CascadingFixture fixture)
{
    private const string Repetido = "uniplus.selecao.processo_seletivo.tipo_de_ato_unico_declarado_mais_de_uma_vez";
    private const string Inexistente = "uniplus.selecao.processo_seletivo.tipo_de_ato_sem_versao_vigente";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Analisar_TipoUnicoNoProduto_ContaTipoDoAtoQuandoInformado(bool informado)
    {
        (CenarioDaRetificacaoAtomica cenarioCriado, string tipo) = await PublicarComTipoUnicoNoProdutoAsync();
        await using CenarioDaRetificacaoAtomica cenario = cenarioCriado;
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        using HttpRequestMessage pedido = Pedido(cenario.ProcessoId, documento, etag);
        pedido.Content = JsonContent.Create(new { configuracao = documento, ato = informado ? new { tipoAtoCodigo = tipo } : null });
        using HttpResponseMessage resposta = await cenario.Cliente.SendAsync(pedido);
        (string? Codigo, string? Campo)[] recusas = await RecusasAsync(resposta, HttpStatusCode.OK);
        recusas.Count(r => r.Codigo == Repetido).Should().Be(informado ? 1 : 0);
        if (informado) await CompararTipoAsync(cenario, documento, tipo, recusas);
    }

    [Fact]
    public async Task Analisar_TipoInexistente_RecusaNoCampoDoAto()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_TipoInexistente_RecusaNoCampoDoAto));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(new { configuracao = documento, ato = new { tipoAtoCodigo = "TIPO_QUE_NAO_EXISTE" } });
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        (await RecusasAsync(resposta, HttpStatusCode.OK)).Should().Contain((Inexistente, "ato.tipoAtoCodigo"));
    }

    private async Task<(CenarioDaRetificacaoAtomica Cenario, string Tipo)> PublicarComTipoUnicoNoProdutoAsync()
    {
        string tipo = $"RETIFICACAO_UNICA_{string.Concat(Guid.CreateVersion7().ToString("N").Select(c => (char)('A' + Convert.ToInt32(c.ToString(), 16))))}";
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await TiposDeAtoSeeder.SemearTipoAsync(fixture.Factory.Services, tipo, unicoPorObjeto: true);
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Tipo único {Guid.CreateVersion7()}",
            ProdutosDaFase =
            [ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Definitivo), ProdutoDaFase.Criar(tipo, null)]
        };
        return (await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, DateTimeOffset.UtcNow), tipo);
    }

    private static async Task CompararTipoAsync(CenarioDaRetificacaoAtomica cenario, JsonObject documento, string tipo, (string? Codigo, string? Campo)[] analise)
    {
        JsonObject corpo = CorpoDa(await cenario.SemearDocumentoAsync());
        corpo["configuracao"] = documento.DeepClone();
        corpo["ato"]!["tipoAtoCodigo"] = tipo;
        using HttpResponseMessage envio = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cenario.Cliente, cenario.ProcessoId, corpo);
        (string? Codigo, string? Campo)[] recusas = await RecusasAsync(envio, HttpStatusCode.UnprocessableEntity);
        analise.Where(r => r.Codigo == Repetido).Should().Equal(recusas.Where(r => r.Codigo == Repetido));
    }
}
