namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O envio da inscrição pelas rotas, com um edital que pede dois itens entre o comprovante de residência e o RG ou a CNH de
/// cada pessoa da família. Pessoas fictícias.
/// </summary>
[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class QuantidadeMinimaPorPessoaNaInscricaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private const string Grupo = "COMPOSICAO_FAMILIAR";
    private const string Marina = "marina";
    private const string Otavio = "otavio";

    private static readonly TipoDocumentoSeedItem Residencia = Tipo("COMPROVANTE_RESIDENCIA");
    private static readonly TipoDocumentoSeedItem Rg = Tipo("RG");
    private static readonly TipoDocumentoSeedItem Cnh = Tipo("CNH");

    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact(DisplayName = "Com a residência e o RG de Marina, a inscrição é recusada por Otávio; com a CNH dele, é aceita")]
    public async Task Enviar_DocumentoPorPessoa_RecusaQuemFaltaEDepoisAceita()
    {
        (Guid processo, Guid residencia, Guid rg, Guid cnh) = await PrepararAsync();
        await AnexarAsync(processo, residencia, pessoa: null);
        await AnexarAsync(processo, rg, Marina);
        await ConferirRecusaPorOtavioAsync(processo, rg);
        await AnexarAsync(processo, cnh, Otavio);

        using HttpResponseMessage aceito = await EnviarComOETagAtualAsync(HttpMethod.Post, processo, "/envio");

        aceito.StatusCode.Should().Be(HttpStatusCode.OK, await aceito.Content.ReadAsStringAsync());
    }

    // O processo publicado e a inscrição com o documento de todos anexado e a família gravada no rascunho.
    private async Task<(Guid Processo, Guid Residencia, Guid Rg, Guid Cnh)> PrepararAsync()
    {
        (Guid Residencia, Guid Rg, Guid Cnh) exigidos = default;
        (Guid processo, _, _) = await _apoio.Processo.PrepararAsync(
            new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero), complementar: p => exigidos = ConfigurarEdital(p));
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        await _apoio.PrepararDocumentoObrigatorioAsync(processo);
        using HttpResponseMessage rascunho = await EnviarComOETagAtualAsync(HttpMethod.Put, processo, string.Empty);
        rascunho.StatusCode.Should().Be(HttpStatusCode.OK, await rascunho.Content.ReadAsStringAsync());
        return (processo, exigidos.Residencia, exigidos.Rg, exigidos.Cnh);
    }

    private static (Guid Residencia, Guid Rg, Guid Cnh) ConfigurarEdital(ProcessoSeletivo processo)
    {
        DefinirFamilia(processo);
        Guid fase = processo.CronogramaFases.Single(static f => f.ColetaInscricao).Id;
        DocumentoExigido residencia = Exigencia(fase, Residencia);
        DocumentoExigido rg = Exigencia(fase, Rg);
        DocumentoExigido cnh = Exigencia(fase, Cnh);
        processo.DefinirDocumentosExigidos([.. processo.RegrasDeComprovacaoSemGrupo, DoisItens(residencia, rg, cnh)])
            .IsSuccess.Should().BeTrue();
        return (residencia.Id, rg.Id, cnh.Id);
    }

    private static void DefinirFamilia(ProcessoSeletivo processo)
    {
        DadoColetado rg = DadoColetadoDeTeste.Coletando("RG_NUMERO", 0).ComRotulo("RG").DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("IDENTIFICADOR").Construir();
        DadoColetado nome = DadoColetadoDeTeste.Coletando("NOME_MEMBRO_FAMILIA", 0).ComRotulo("Nome")
            .DeTexto("NOME_PESSOA").ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("PESSOAL").Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando(Grupo, 0).ComOcorrencias(0, null)
            .ComObrigatoriedade(Obrigatoriedade.Nunca).ComCampos(nome).Construir();
        processo.DefinirItens([rg], grupos: [grupo]).IsSuccess.Should().BeTrue();
    }

    private static DocumentoExigido Exigencia(Guid fase, TipoDocumentoSeedItem tipo) => new DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(
            tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.De(tipo.ClassificacaoProtecao)))
        .ComMomento(new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)))
        .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [DocumentoExigidoBaseLegal.Criar(
            "Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]))
        .ComRequisitos(RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!))
        .Construir();

    private static RegraDeComprovacao DoisItens(DocumentoExigido residencia, DocumentoExigido rg, DocumentoExigido cnh)
    {
        RegraDeComprovacao identidadeDeCadaPessoa = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(cnh, 1).Value!],
            grupoDoFormularioParaRepeticao: Grupo).Value!;
        return RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 3, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(residencia, 0).Value!, identidadeDeCadaPessoa]).Value!;
    }

    private static TipoDocumentoSeedItem Tipo(string codigo) => TipoDocumentoSeed.Itens.Single(i => i.Codigo == codigo);

    private async Task<HttpResponseMessage> EnviarComOETagAtualAsync(HttpMethod metodo, Guid processo, string sufixo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        return await _apoio.Processo.EnviarComoCandidatoAsync(
            metodo, processo, Pedido(json.RootElement), true, leitura.Headers.ETag!.Tag, sufixo, host);
    }

    private static object Pedido(JsonElement inscricao) => new
    {
        ofertaCursoId = inscricao.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(),
        respostas = InscricaoPelaBordaDeTeste.RespostasDoEnvio(),
        grupos = new Dictionary<string, object[]> { [Grupo] = [Membro(Marina, "Marina Drumond"), Membro(Otavio, "Otávio Drumond")] },
        aceites = Array.Empty<object>(),
    };

    private static object Membro(string id, string nome) =>
        new { id, respostas = new Dictionary<string, object> { ["NOME_MEMBRO_FAMILIA"] = nome } };

    private async Task AnexarAsync(Guid processo, Guid exigencia, string? pessoa)
    {
        using HttpResponseMessage inicio = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo,
            new { exigenciaId = exigencia, ocorrenciaId = pessoa, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }, false);
        string corpo = await inicio.Content.ReadAsStringAsync();
        inicio.StatusCode.Should().Be(HttpStatusCode.Created, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        await ConfirmarEVerificarAsync(processo, json.RootElement.GetProperty("arquivoId").GetGuid());
    }

    private async Task ConfirmarEVerificarAsync(Guid processo, Guid arquivo)
    {
        using HttpResponseMessage confirmacao = await _apoio.EnviarAoArquivoAsync(
            HttpMethod.Post, processo, $"envios/{arquivo}/confirmacao", new { etag = "\"etag\"" });
        confirmacao.StatusCode.Should().Be(HttpStatusCode.OK, await confirmacao.Content.ReadAsStringAsync());
        await _apoio.VerificarArquivoAsync(arquivo);
    }

    private async Task ConferirRecusaPorOtavioAsync(Guid processo, Guid rg)
    {
        using HttpResponseMessage recusado = await EnviarComOETagAtualAsync(HttpMethod.Post, processo, "/envio");
        using JsonDocument problema = JsonDocument.Parse(await recusado.Content.ReadAsStringAsync());
        recusado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, problema.RootElement.ToString());
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString(), e.GetProperty("message").GetString()))
            .Should().Equal(($"documentos.{rg}.{Otavio}", "uniplus.selecao.inscricao.documento_obrigatorio_ausente",
                $"Envie os documentos obrigatórios conforme o edital: {Rg.Nome} ou {Cnh.Nome}."));
    }
}
