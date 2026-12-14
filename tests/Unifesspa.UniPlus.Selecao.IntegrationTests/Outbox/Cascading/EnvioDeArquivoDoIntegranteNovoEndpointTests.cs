namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class EnvioDeArquivoDoIntegranteNovoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private const string Grupo = "COMPOSICAO_FAMILIAR";
    private const string Novo = "membro-novo";
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enviar_ArquivoPreparadoParaIntegranteNovo_IntegraSomenteSeIntegranteForEnviado(bool incluirNovo)
    {
        (Guid processo, Guid exigencia) = await PrepararAsync();
        Guid arquivo = await PrepararArquivoAsync(processo, exigencia);
        using HttpResponseMessage envio = await EnviarAsync(processo, incluirNovo);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        ConferirArquivoEComprovante(processo, exigencia, arquivo, incluirNovo);
    }

    private async Task<(Guid Processo, Guid Exigencia)> PrepararAsync()
    {
        Guid exigencia = Guid.Empty;
        (Guid processo, _, _) = await _apoio.Processo.PrepararAsync(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.Zero),
            complementar: p => exigencia = ConfigurarFamilia(p));
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 0, TimeSpan.Zero));
        await _apoio.PrepararDocumentoObrigatorioAsync(processo);
        using HttpResponseMessage envio = await EnviarAsync(processo, false);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 5, 12, 0, 1, TimeSpan.Zero));
        return (processo, exigencia);
    }

    private static Guid ConfigurarFamilia(ProcessoSeletivo processo)
    {
        DefinirCamposDaFamilia(processo);
        TipoDocumentoSeedItem tipo = TipoDocumentoSeed.Itens[0];
        DocumentoExigido documento = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.De(tipo.ClassificacaoProtecao)))
            .ComMomento(new MomentoDaExigencia(processo.CronogramaFases.Single(f => f.ColetaInscricao).Id, null,
                FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)).Construir();
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(documento, 3, grupoDoFormularioParaRepeticao: Grupo).Value!;
        processo.DefinirDocumentosExigidos([.. processo.RegrasDeComprovacaoSemGrupo, regra]).IsSuccess.Should().BeTrue();
        return documento.Id;
    }

    private static void DefinirCamposDaFamilia(ProcessoSeletivo processo)
    {
        DadoColetado rg = DadoColetadoDeTeste.Coletando("RG_NUMERO", 0).ComRotulo("RG").DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("IDENTIFICADOR").Construir();
        DadoColetado nome = DadoColetadoDeTeste.Coletando("NOME_MEMBRO_FAMILIA", 0).ComRotulo("Nome")
            .DeTexto("NOME_PESSOA").ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("PESSOAL").Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando(Grupo, 0).ComOcorrencias(0, null)
            .ComObrigatoriedade(Obrigatoriedade.Nunca).ComCampos(nome).Construir();
        processo.DefinirItens([rg], grupos: [grupo]).IsSuccess.Should().BeTrue();
    }

    private async Task<Guid> PrepararArquivoAsync(Guid processo, Guid exigencia)
    {
        using HttpResponseMessage inicio = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo,
            new { exigenciaId = exigencia, ocorrenciaId = Novo, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }, false);
        inicio.StatusCode.Should().Be(HttpStatusCode.Created, await inicio.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await inicio.Content.ReadAsStringAsync());
        Guid arquivo = json.RootElement.GetProperty("arquivoId").GetGuid();
        using HttpResponseMessage confirmacao = await _apoio.EnviarAoArquivoAsync(HttpMethod.Post, processo, $"envios/{arquivo}/confirmacao", new { etag = "\"etag\"" });
        confirmacao.StatusCode.Should().Be(HttpStatusCode.OK, await confirmacao.Content.ReadAsStringAsync());
        using JsonDocument confirmado = JsonDocument.Parse(await confirmacao.Content.ReadAsStringAsync());
        confirmado.RootElement.GetProperty("daCorrecaoPendente").GetBoolean().Should().BeTrue();
        await _apoio.VerificarArquivoAsync(arquivo);
        return arquivo;
    }

    private async Task<HttpResponseMessage> EnviarAsync(Guid processo, bool incluirNovo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = Pedido(json.RootElement, incluirNovo);
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        return await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
    }

    private static object Pedido(JsonElement inscricao, bool incluirNovo) => new
    {
        ofertaCursoId = inscricao.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(),
        respostas = InscricaoPelaBordaDeTeste.RespostasDoEnvio(),
        grupos = new Dictionary<string, object[]> { [Grupo] = incluirNovo ? [Membro("membro-1"), Membro(Novo)] : [Membro("membro-1")] },
        aceites = Array.Empty<object>(),
    };

    private static object Membro(string id) => new { id, respostas = new Dictionary<string, object> { ["NOME_MEMBRO_FAMILIA"] = "Pessoa fictícia" } };

    private void ConferirArquivoEComprovante(Guid processo, Guid exigencia, Guid arquivoId, bool incluido)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        ArquivoDaApresentacao arquivo = db.ArquivosDaApresentacao.AsNoTracking().Single(a => a.Id == arquivoId);
        arquivo.ApresentacaoId.HasValue.Should().Be(incluido);
        arquivo.ApresentacaoDaCorrecaoPendenteId.HasValue.Should().Be(!incluido);
        db.CorrecoesPendentes.Any(c => c.InscricaoId == inscricao).Should().Be(!incluido);
        if (incluido)
            db.ApresentacoesDeDocumento.Any(a => a.Id == arquivo.ApresentacaoId && a.ExigenciaId == exigencia && a.GrupoCodigo == Grupo && a.MembroId == Novo).Should().BeTrue();
        List<ComprovanteInscricao> comprovantes = db.ComprovantesInscricao.AsNoTracking().Where(c => c.InscricaoId == inscricao).OrderBy(c => c.Instante).ThenBy(c => c.Id).ToList();
        comprovantes.Should().HaveCount(2);
        comprovantes[1].Documentos.SelectMany(d => d.Arquivos).Select(a => a.HashSha256).Contains(ApoioDaInscricaoEnviadaNoEndpoint.HashDoArquivo(arquivoId)).Should().Be(incluido);
    }
}
