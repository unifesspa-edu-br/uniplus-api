namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class EnvioDaCorrecaoComArquivoRetiradoEndpointTests(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Obter_ArquivoRetirado_MostraAlteracaoMesmoDepoisDoPrazo()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, _apoio.ArquivoEnviado(processo));
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using JsonDocument aberta = await ObterAsync(processo);
        JsonElement alteracao = aberta.RootElement.GetProperty("alteracaoNaoEnviada");
        alteracao.GetProperty("formulariosComArquivoAlterado").GetArrayLength().Should().Be(1);
        DateTimeOffset fim = aberta.RootElement.GetProperty("prazoDaCorrecao").GetProperty("fim").GetDateTimeOffset();
        fixture.Factory.Relogio.ParaNo(fim.AddSeconds(1));
        using JsonDocument fechada = await ObterAsync(processo);
        JsonElement alteracaoFechada = fechada.RootElement.GetProperty("alteracaoNaoEnviada");
        alteracaoFechada.GetProperty("formulariosComArquivoAlterado").GetArrayLength().Should().Be(1);
        fechada.RootElement.GetProperty("prazoDaCorrecao").GetProperty("aberto").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Obter_ArquivoPreparadoEEnvioAceito_MostraEDepoisLimpaAlteracao()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        using JsonDocument inicial = await ObterAsync(processo);
        inicial.RootElement.GetProperty("alteracaoNaoEnviada").ValueKind.Should().Be(JsonValueKind.Null);
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);
        using JsonDocument preparada = await ObterAsync(processo);
        preparada.RootElement.GetProperty("alteracaoNaoEnviada").GetProperty("formulariosComArquivoAlterado").GetArrayLength().Should().Be(1);
        using HttpResponseMessage envio = await EnviarCorrecaoAsync(processo);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        using JsonDocument enviada = await ObterAsync(processo);
        enviada.RootElement.GetProperty("alteracaoNaoEnviada").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private async Task<JsonDocument> ObterAsync(Guid processo)
    {
        using HttpResponseMessage resposta = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Avaliar_ArquivoUnicoRetirado_ExigenciaObrigatoriaNaoFicaAtendida()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, _apoio.ArquivoEnviado(processo));
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage avaliacao = await AvaliarAsync(processo);
        string corpo = await avaliacao.Content.ReadAsStringAsync();
        avaliacao.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        corpo.Should().Contain("PENDENTE", "o único arquivo da exigência obrigatória foi retirado; corpo: " + corpo);
        corpo.Should().NotContain("SATISFEITA", "a exigência não pode constar como satisfeita; corpo: " + corpo);
    }

    [Fact]
    public async Task Enviar_RetiraOUnicoArquivoObrigatorio_RecusaEMantemComprovanteAnterior()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, _apoio.ArquivoEnviado(processo));
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage envio = await EnviarCorrecaoAsync(processo);

        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await envio.Content.ReadAsStringAsync());
        ArquivosDosComprovantes(processo).Should().HaveCount(1);
    }

    [Fact]
    public async Task Enviar_RetiraOriginalEAnexaNovoVerificado_NovoComprovanteListaSoONovo()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, original);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage envio = await EnviarCorrecaoAsync(processo);

        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        List<int> porComprovante = ArquivosDosComprovantes(processo);
        porComprovante.Should().Equal(1, 1);
        HashesDoUltimoComprovante(processo).Should().Equal(ApoioDaInscricaoEnviadaNoEndpoint.HashDoArquivo(novo));
    }

    [Fact]
    public async Task Enviar_RetiraSoOVerso_AceitaEComprovanteListaSoAFrente()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync(arquivos: 2);
        IReadOnlyList<Guid> arquivos = _apoio.ArquivosEnviados(processo);
        arquivos.Should().HaveCount(2);
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, arquivos[1]);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage envio = await EnviarCorrecaoAsync(processo);

        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        ArquivosDosComprovantes(processo).Should().Equal(2, 1);
        HashesDoUltimoComprovante(processo).Should().Equal(ApoioDaInscricaoEnviadaNoEndpoint.HashDoArquivo(arquivos[0]));
    }

    [Fact]
    public async Task Enviar_RetiraFrenteEVerso_RecusaEMantemComprovanteAnterior()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync(arquivos: 2);
        foreach (Guid arquivo in _apoio.ArquivosEnviados(processo))
        {
            using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, arquivo);
            retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using HttpResponseMessage envio = await EnviarCorrecaoAsync(processo);

        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await envio.Content.ReadAsStringAsync());
        ArquivosDosComprovantes(processo).Should().Equal(2);
    }

    private async Task<HttpResponseMessage> AvaliarAsync(Guid processo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processo}/inscricao/avaliacoes", UriKind.Relative));
        ApoioDoProcessoParaEnvioDeDocumento.PrepararHeaders(pedido, true, "");
        pedido.Headers.Remove("Accept");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.avaliacao-da-inscricao.v1+json");
        pedido.Content = System.Net.Http.Json.JsonContent.Create(new { });
        return await cliente.SendAsync(pedido);
    }

    private async Task<HttpResponseMessage> EnviarCorrecaoAsync(Guid processo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        return await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
    }

    private List<string> HashesDoUltimoComprovante(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.ComprovantesInscricao.AsNoTracking().Where(c => c.InscricaoId == inscricao).OrderByDescending(c => c.Instante).ThenByDescending(c => c.Id).ToList()
            .First().Documentos.SelectMany(d => d.Arquivos).Select(a => a.HashSha256).ToList();
    }

    private List<int> ArquivosDosComprovantes(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        return db.ComprovantesInscricao.AsNoTracking().Where(c => c.InscricaoId == inscricao).OrderBy(c => c.Instante).ThenBy(c => c.Id).ToList()
            .Select(c => c.Documentos.Sum(d => d.Arquivos.Count)).ToList();
    }
}
