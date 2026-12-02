namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class RetiradaDeArquivoNaCorrecaoEndpointTests(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);
    [Fact]
    public async Task Retirar_ArquivoEnviado_PreservaArquivoERegistraIdentificadorNaCorrecao()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = _apoio.ArquivoEnviado(processo);
        string antes = _apoio.EstadoDoArquivo(arquivo);
        using HttpResponseMessage resposta = await _apoio.RetirarAsync(processo, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        _apoio.EstadoDoArquivo(arquivo).Should().Be(antes);
        await ConferirRetiradaAsync(processo, arquivo);
    }

    [Fact]
    public async Task Retirar_ArquivoDaCorrecao_ApagaEAgendaLimpeza()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        string chave = _apoio.ChaveDoArquivo(arquivo);
        using HttpResponseMessage resposta = await _apoio.RetirarAsync(processo, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.ArquivosDaApresentacao.Any(a => a.Id == arquivo).Should().BeFalse();
        db.ArquivosAApagar.Any(a => a.ObjectKey == chave).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retirar_ArquivoSolto_RespondeNaoEncontrado(bool substituido)
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = _apoio.ArquivoEnviado(processo);
        await TornarArquivoSoltoAsync(arquivo);
        if (substituido) await MarcarComoSubstituidoAsync(arquivo);
        using HttpResponseMessage resposta = await _apoio.RetirarAsync(processo, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("arquivo_nao_encontrado");
    }

    [Fact]
    public async Task Retirar_AposPrazoDoFormulario_Recusa()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = _apoio.ArquivoEnviado(processo);
        fixture.Factory.Relogio.ParaNo(new DateTimeOffset(2027, 3, 21, 12, 0, 0, TimeSpan.Zero));
        using HttpResponseMessage resposta = await _apoio.RetirarAsync(processo, arquivo);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("formulario_processo.envio_fora_do_prazo");
    }

    [Fact]
    public async Task Retirar_ArquivoDeOutraPessoa_RespondeNaoEncontrado()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid arquivo = _apoio.ArquivoEnviado(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Delete, $"/api/selecao/processos-seletivos/{processo}/inscricao/documentos/arquivos/{arquivo}");
        ApoioDoProcessoParaEnvioDeDocumento.PrepararHeaders(pedido, false, "");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ler_RetiradaEArquivoDaCorrecao_InformaAsMarcacoes()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid enviado = _apoio.ArquivoEnviado(processo);
        Guid correcao = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, enviado);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        LocalizarArquivo(json.RootElement, enviado).GetProperty("retiradoNaCorrecaoPendente").GetBoolean().Should().BeTrue();
        LocalizarArquivo(json.RootElement, correcao).GetProperty("daCorrecaoPendente").GetBoolean().Should().BeTrue();
    }

    private async Task ConferirRetiradaAsync(Guid processo, Guid arquivo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await db.Inscricoes.Where(i => i.ProcessoSeletivoId == processo).Select(i => i.Id).SingleAsync();
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        (await repositorio.ObterDaInscricaoAsync(inscricao)).Todas.Single().ArquivosRetirados.Should().Contain(arquivo);
    }

    private async Task TornarArquivoSoltoAsync(Guid arquivoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ArquivoDaApresentacao arquivo = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId);
        ApresentacaoDeDocumento documento = await db.ApresentacoesDeDocumento.SingleAsync(d => d.Id == arquivo.ApresentacaoId);
        arquivo.ApresentarNoFimDoPrazo(fixture.Factory.Relogio.GetUtcNow());
        arquivo.Retirar(documento);
        await db.SaveChangesAsync();
    }

    private async Task MarcarComoSubstituidoAsync(Guid arquivoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ArquivoDaApresentacao arquivo = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId);
        db.Entry(arquivo).Property(a => a.Situacao).CurrentValue = SituacaoDoArquivoDoCandidato.Substituido;
        await db.SaveChangesAsync();
    }

    private static JsonElement LocalizarArquivo(JsonElement elemento, Guid arquivo)
    {
        if (elemento.ValueKind == JsonValueKind.Object && elemento.TryGetProperty("arquivoId", out JsonElement id) && id.GetGuid() == arquivo)
            return elemento;
        IEnumerable<JsonElement> filhos = elemento.ValueKind switch
        {
            JsonValueKind.Object => elemento.EnumerateObject().Select(static p => p.Value),
            JsonValueKind.Array => elemento.EnumerateArray(),
            _ => []
        };
        return filhos.Select(filho => LocalizarArquivo(filho, arquivo)).FirstOrDefault(static encontrado => encontrado.ValueKind == JsonValueKind.Object);
    }
}
