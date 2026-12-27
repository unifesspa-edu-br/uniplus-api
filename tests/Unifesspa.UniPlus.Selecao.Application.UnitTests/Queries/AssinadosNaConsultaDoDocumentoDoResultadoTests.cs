namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class AssinadosNaConsultaDoDocumentoDoResultadoTests
{
    [Fact(DisplayName = "O documento em geração não consulta arquivos assinados")]
    public async Task Obter_EmGeracao_NaoConsultaAssinados()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        await LerAsync(cenario);
        await cenario.Arquivos.DidNotReceiveWithAnyArgs().ListarAssinadosDosArquivosAsync(default, default!, default);
    }

    [Fact(DisplayName = "O documento pronto sem envios não traz arquivos assinados")]
    public async Task Obter_SemEnvios_SemAssinados()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos.Should().OnlyContain(a => a.Assinado == null && a.AssinadoConfirmado == null);
    }

    [Fact(DisplayName = "O envio pendente aparece sem arquivo assinado confirmado")]
    public async Task Obter_EnvioPendente_MostraEnvioSemConfirmado()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoAPublicar envio = Envio(cenario, 0);
        ConfigurarEnvios(cenario, envio);
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos[0].Assinado?.Id.Should().Be(envio.Id);
        resposta.Arquivos[0].AssinadoConfirmado.Should().BeNull();
    }

    [Theory(DisplayName = "O envio novo em verificação ou recusado mantém o arquivo assinado confirmado anteriormente")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_EnvioNovoEmVerificacaoOuRecusado_MantemConfirmadoAntigo(bool recusado)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoAPublicar antigo = Envio(cenario, 0);
        Confirmar(antigo, cenario);
        DocumentoAPublicar novo = Envio(cenario, 0);
        novo.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        if (recusado) novo.RegistrarRecusa(MotivoDeRecusaDoArquivo.SemAssinatura).Should().BeTrue();
        ConfigurarEnvios(cenario, novo, antigo);
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos[0].Assinado?.Id.Should().Be(novo.Id);
        resposta.Arquivos[0].AssinadoConfirmado.Should().Be(new AssinadoConfirmadoDoResultadoDto(antigo.Id, antigo.ConfirmadoEm.GetValueOrDefault()));
    }

    [Fact(DisplayName = "O arquivo assinado confirmado mais tarde prevalece sobre o enviado depois")]
    public async Task Obter_ConfirmadosForaDaOrdemDeEnvio_IndicaOConfirmadoPorUltimo()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoAPublicar primeiro = Envio(cenario, 0);
        DocumentoAPublicar segundo = Envio(cenario, 0);
        Confirmar(segundo, cenario);
        cenario.Relogio.Advance(TimeSpan.FromMinutes(1));
        Confirmar(primeiro, cenario);
        ConfigurarEnvios(cenario, segundo, primeiro);
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos[0].AssinadoConfirmado?.Id.Should().Be(primeiro.Id);
    }

    [Theory(DisplayName = "Após a publicação, os envios confirmados ou recusados depois não aparecem")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_PublicadoComEnvioPosterior_MostraAssinadoDoAto(bool recusado)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoAPublicar usado = Envio(cenario, 0);
        Confirmar(usado, cenario);
        DocumentoAPublicar posterior = Envio(cenario, 0);
        ConcluirEnvioPosterior(posterior, cenario, recusado);
        ConfigurarEnvios(cenario, posterior, usado);
        cenario.Atos.ListarDocumentosJaUsadosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { usado.Id });
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos[0].Assinado?.Id.Should().Be(usado.Id);
        resposta.Arquivos[0].AssinadoConfirmado.Should().Be(new AssinadoConfirmadoDoResultadoDto(usado.Id, usado.ConfirmadoEm.GetValueOrDefault()));
    }

    [Fact(DisplayName = "Cada arquivo PDF recebe seus próprios envios assinados")]
    public async Task Obter_EnviosDePdfsDiferentes_CadaArquivoRecebeSeusEnvios()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        DocumentoAPublicar primeiro = Envio(cenario, 0);
        DocumentoAPublicar segundo = Envio(cenario, 1);
        ConfigurarEnvios(cenario, segundo, primeiro);
        DocumentoDoResultadoDto resposta = await LerAsync(cenario);
        resposta.Arquivos.Select(a => a.Assinado?.Id).Should().Equal(primeiro.Id, segundo.Id, null, null, null);
        await cenario.Arquivos.Received(1).ListarAssinadosDosArquivosAsync(cenario.ProcessoId,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 5), Arg.Any<CancellationToken>());
    }

    private static DocumentoAPublicar Envio(CenarioDoDocumentoDoResultado cenario, int indice)
    {
        Guid id = cenario.Documento.Arquivos[indice].DocumentoAPublicarId;
        DocumentoAPublicar gerado = cenario.ArquivosGerados.Single(a => a.Id == id);
        return DocumentoAPublicar.IniciarAssinado(gerado, cenario.Relogio, TimeSpan.FromMinutes(15));
    }

    private static void Confirmar(DocumentoAPublicar envio, CenarioDoDocumentoDoResultado cenario)
    {
        envio.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        envio.RegistrarVerificado(100, new string('e', 64), cenario.Relogio.GetUtcNow(),
            envio.ChaveDefinitivaPrevista, comparadoComOGerado: true).Should().BeTrue();
    }

    private static void ConcluirEnvioPosterior(DocumentoAPublicar envio, CenarioDoDocumentoDoResultado cenario, bool recusado)
    {
        cenario.Relogio.Advance(TimeSpan.FromMinutes(1));
        if (!recusado)
        {
            Confirmar(envio, cenario);
            return;
        }
        envio.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        envio.RegistrarRecusa(MotivoDeRecusaDoArquivo.SemAssinatura).Should().BeTrue();
    }

    private static void ConfigurarEnvios(CenarioDoDocumentoDoResultado cenario, params DocumentoAPublicar[] envios) =>
        cenario.Arquivos.ListarAssinadosDosArquivosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(envios);

    private static async Task<DocumentoDoResultadoDto> LerAsync(CenarioDoDocumentoDoResultado cenario) =>
        (await ObterDocumentoDoResultadoQueryHandler.Handle(new(cenario.ProcessoId, cenario.Item, cenario.Documento.Id),
            cenario.Consulta(), CancellationToken.None)).Value!;
}
