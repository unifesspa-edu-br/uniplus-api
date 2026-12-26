namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class DocumentoDispensadoNaConsultaDaInscricaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact(DisplayName = "Na consulta da inscrição, o documento verificado dispensa o outro do mesmo conjunto")]
    public async Task Avaliar_ConjuntoAtendido_MarcaOOutroDocumento()
    {
        (Guid processo, Guid enviado, Guid outro) = await PrepararAsync();
        (await DispensadoAsync(processo, outro)).Should().BeFalse("nada foi enviado");

        await AnexarVerificadoAsync(processo, enviado);

        (await DispensadoAsync(processo, outro)).Should().BeTrue();
        (await DispensadoAsync(processo, enviado)).Should().BeFalse("é o documento que atende o conjunto");
    }

    private async Task<(Guid Processo, Guid Enviado, Guid Outro)> PrepararAsync()
    {
        (Guid Primeiro, Guid Segundo) documentos = default;
        (Guid processo, _, _) = await _apoio.Processo.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero),
            complementar: p => documentos = ExigirUmEntreDois(p));
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        return (processo, documentos.Primeiro, documentos.Segundo);
    }

    private static (Guid Primeiro, Guid Segundo) ExigirUmEntreDois(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.Single(static f => f.ColetaInscricao).Id;
        DocumentoExigido primeiro = Documento(fase, TipoDocumentoSeed.Itens[0]), segundo = Documento(fase, TipoDocumentoSeed.Itens[1]);
        RegraDeComprovacao umBasta = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 9, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(primeiro, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(segundo, 1).Value!]).Value!;
        processo.DefinirDocumentosExigidos([.. processo.RegrasDeComprovacaoSemGrupo, umBasta]).IsSuccess.Should().BeTrue();
        return (primeiro.Id, segundo.Id);
    }

    private static DocumentoExigido Documento(Guid fase, TipoDocumentoSeedItem tipo) =>
        new DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.De(tipo.ClassificacaoProtecao)))
            .ComMomento(new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!))
            .Construir();

    private async Task AnexarVerificadoAsync(Guid processo, Guid exigencia)
    {
        using HttpResponseMessage inicio = await _apoio.Processo.IniciarAsync(processo, exigencia);
        inicio.StatusCode.Should().Be(HttpStatusCode.Created, await inicio.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await inicio.Content.ReadAsStringAsync());
        Guid arquivo = json.RootElement.GetProperty("arquivoId").GetGuid();
        using HttpResponseMessage confirmacao = await _apoio.EnviarAoArquivoAsync(HttpMethod.Post, processo, $"envios/{arquivo}/confirmacao", new { etag = "\"etag\"" });
        confirmacao.StatusCode.Should().Be(HttpStatusCode.OK, await confirmacao.Content.ReadAsStringAsync());
        await _apoio.VerificarArquivoAsync(arquivo);
    }

    private async Task<bool> DispensadoAsync(Guid processo, Guid exigencia)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processo}/inscricao/avaliacoes", UriKind.Relative));
        ApoioDoProcessoParaEnvioDeDocumento.PrepararHeaders(pedido, true, "");
        pedido.Headers.Remove("Accept");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.avaliacao-da-inscricao.v1+json");
        pedido.Content = System.Net.Http.Json.JsonContent.Create(new { });
        using HttpResponseMessage avaliacao = await cliente.SendAsync(pedido);
        avaliacao.StatusCode.Should().Be(HttpStatusCode.OK, await avaliacao.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await avaliacao.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("documentos").GetProperty("fases").EnumerateArray()
            .SelectMany(static f => f.GetProperty("documentos").EnumerateArray())
            .Single(d => d.GetProperty("exigenciaId").GetGuid() == exigencia)
            .GetProperty("dispensadoPeloGrupo").GetBoolean();
    }
}
