namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Tracking;

[Collection(EntregaDaCopia.Name)]
public sealed class VerificacaoDoArquivoDoModeloTests(EntregaDaCopiaFixture fixture)
{
    private readonly VerificacaoDoModeloDeTeste _teste = new(fixture);

    [Fact]
    public async Task Confirmar_ComETag_GravaVerificacaoEPublicaPedido()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync();
        ITrackedSession sessao = await _teste.RastrearAsync(async () =>
        {
            using HttpResponseMessage resposta = await _teste.ConfirmarAsync(modelo, arquivo.Id, "etag");
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        });
        (await _teste.LerArquivoAsync(modelo, arquivo.Id)).Situacao.Should().Be(SituacaoDoArquivoDoModelo.EmVerificacao);
        sessao.Sent.MessagesOf<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle(p => p.ArquivoId == arquivo.Id
            && p.ETag == "etag" && p.ChaveDeEnvio == arquivo.ObjectKey && p.ChaveDefinitiva == arquivo.ChaveDefinitivaPrevista
            && p.Destino == DestinoDoResultado.Configuracao);
        await _teste.AguardarReconferenciaAsync(arquivo.Id);
    }

    [Fact]
    public async Task Confirmar_SemETag_RetornaErroNoCampo()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync();
        using HttpResponseMessage resposta = await _teste.ConfirmarAsync(modelo, arquivo.Id, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).Should().Contain("etag");
        (await _teste.LerArquivoAsync(modelo, arquivo.Id)).Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    [Fact]
    public async Task Arquivo_EmVerificacao_NaoPermiteAcessoNemAtivacao()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync(emVerificacao: true);
        using HttpResponseMessage acesso = await _teste.EnviarAsync(HttpMethod.Get, $"{modelo:D}/arquivos/{arquivo.Id:D}/acesso");
        using HttpResponseMessage ativacao = await _teste.EnviarAsync(HttpMethod.Post, $"{modelo:D}/ativacao");
        acesso.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ativacao.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        fixture.Factory.Acervo.Recebeu(arquivo.Id).Should().BeFalse();
    }

    [Theory]
    [InlineData(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca, "NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA", "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.")]
    [InlineData(MotivoDaRecusa.PdfComSenha, "PDF_COM_SENHA", "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    public async Task Resultado_Recusado_ExibeMotivoENaoLiberaArquivo(MotivoDaRecusa motivo, string codigo, string mensagem)
    {
        using IDisposable instante = Congelar();
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await _teste.SemearAsync(emVerificacao: true, ativo: true);
        await _teste.RastrearEntregaAsync(() => _teste.EntregarAsync(new(arquivo.Id, VeredictoDaVerificacao.Recusado, motivo, null, null, FormatoDoArquivo.Pdf)));
        using HttpResponseMessage leitura = await _teste.EnviarAsync(HttpMethod.Get, $"{modelo:D}");
        JsonElement dto = (await leitura.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("arquivos").EnumerateArray()
            .Single(a => a.GetProperty("id").GetGuid() == arquivo.Id);
        dto.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("RECUSADO");
        dto.GetProperty("motivoDaRecusa").GetString().Should().Be(codigo);
        dto.GetProperty("mensagem").GetString().Should().Be(mensagem);
        using HttpResponseMessage acesso = await _teste.EnviarAsync(HttpMethod.Get, $"{modelo:D}/arquivos/{arquivo.Id:D}/acesso");
        acesso.StatusCode.Should().Be(HttpStatusCode.NotFound);
        fixture.Factory.Acervo.Recebeu(arquivo.Id).Should().BeFalse();
    }
    private IDisposable Congelar() => fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
