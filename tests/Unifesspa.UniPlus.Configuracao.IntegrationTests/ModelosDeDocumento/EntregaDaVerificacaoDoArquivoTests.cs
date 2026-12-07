namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Tracking;

[Collection(EntregaDaCopia.Name)]
public sealed class EntregaDaVerificacaoDoArquivoTests(EntregaDaCopiaFixture fixture)
{
    private readonly VerificacaoDoModeloDeTeste _teste = new(fixture);

    [Fact]
    public async Task Resultado_Verificado_ConfirmaArquivoELiberaAcesso()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync(emVerificacao: true);
        string hash = new('a', 64);
        ResultadoDaVerificacaoDeArquivo resultado = new(arquivo.Id, VeredictoDaVerificacao.Verificado,
            MotivoDaRecusa.NaoSeAplica, hash, 42, FormatoDoArquivo.Pdf);
        await _teste.RastrearEntregaAsync(() => _teste.EntregarAsync(resultado));
        ArquivoDoModeloDeDocumento lido = await _teste.LerArquivoAsync(modelo, arquivo.Id);
        lido.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        lido.HashSha256.Should().Be(hash);
        lido.ObjectKeyConfirmado.Should().Be(arquivo.ChaveDefinitivaPrevista);
        await VerificarAcessoAsync(modelo, arquivo);
    }

    private async Task VerificarAcessoAsync(Guid modelo, ArquivoDoModeloDeDocumento arquivo)
    {
        using HttpResponseMessage resposta = await _teste.EnviarAsync(HttpMethod.Get, $"{modelo:D}/arquivos/{arquivo.Id:D}/acesso");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Uri endereco = new(corpo.GetProperty("url").GetString()!);
        string bucket = fixture.Factory.Services.GetRequiredService<IOptions<ArquivosVerificadosOptions>>().Value.BucketDefinitivo;
        Uri.UnescapeDataString(endereco.AbsolutePath).Should().Be($"/{bucket}/{arquivo.ChaveDefinitivaPrevista}");
    }

    [Fact]
    public async Task Resultado_Repetido_NaoAlteraOPrimeiroResultado()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync(emVerificacao: true);
        ResultadoDaVerificacaoDeArquivo primeiro = Recusado(arquivo.Id);
        await _teste.RastrearEntregaAsync(() => _teste.EntregarAsync(primeiro));
        ResultadoDaVerificacaoDeArquivo repetido = new(arquivo.Id, VeredictoDaVerificacao.Verificado,
            MotivoDaRecusa.NaoSeAplica, new string('a', 64), 42, FormatoDoArquivo.Pdf);
        await _teste.RastrearEntregaAsync(() => _teste.EntregarAsync(repetido));
        ArquivoDoModeloDeDocumento lido = await _teste.LerArquivoAsync(modelo, arquivo.Id);
        lido.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Recusado);
        lido.HashSha256.Should().BeNull();
        fixture.Factory.Acervo.Recebeu(arquivo.Id).Should().BeFalse();
    }

    [Fact]
    public async Task Conferir_AntesEDepoisDoResultado_RepublicaSomenteEmVerificacao()
    {
        using IDisposable instante = Congelar();
        (_, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync(emVerificacao: true);
        ITrackedSession antes = await _teste.RastrearAsync(() => _teste.ConferirAsync(arquivo.Id));
        antes.Sent.MessagesOf<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle(p => p.ArquivoId == arquivo.Id && p.ETag == "etag");
        await _teste.AguardarReconferenciaAsync(arquivo.Id);
        await _teste.RastrearEntregaAsync(() => _teste.EntregarAsync(Recusado(arquivo.Id)));
        ITrackedSession depois = await _teste.RastrearAsync(() => _teste.ConferirAsync(arquivo.Id));
        depois.Sent.MessagesOf<PedidoDeVerificacaoDeArquivo>().Should().NotContain(p => p.ArquivoId == arquivo.Id);
    }

    [Fact]
    public async Task Confirmar_SegundoArquivoDoFormatoEmVerificacao_Recusa()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, Guid primeiro, Guid segundo) = await _teste.SemearDoisAsync();
        using HttpResponseMessage aceita = await _teste.ConfirmarAsync(modelo, primeiro, "etag");
        using HttpResponseMessage recusa = await _teste.ConfirmarAsync(modelo, segundo, "etag");
        aceita.StatusCode.Should().Be(HttpStatusCode.OK);
        recusa.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await recusa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("uniplus.configuracao.modelo_documento.formato_ja_existe_no_modelo");
        (await _teste.LerArquivoAsync(modelo, segundo)).Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    private static ResultadoDaVerificacaoDeArquivo Recusado(Guid arquivo) =>
        new(arquivo, VeredictoDaVerificacao.Recusado, MotivoDaRecusa.PdfComSenha, null, null, FormatoDoArquivo.Pdf);

    private IDisposable Congelar() => fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
