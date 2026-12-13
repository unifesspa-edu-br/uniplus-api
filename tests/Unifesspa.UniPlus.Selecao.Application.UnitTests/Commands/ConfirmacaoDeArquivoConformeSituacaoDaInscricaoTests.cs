namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConfirmacaoDeArquivoConformeSituacaoDaInscricaoTests
{
    [Fact]
    public async Task Confirmar_Rascunho_CarregaArquivosSomenteParaResposta()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.Rascunho();
        ArquivoDaApresentacao arquivo = cenario.ArquivoPendente(inscricao);
        ConfirmacaoDoEnvioDeDocumento confirmacao = cenario.Confirmacao();
        Result<ArquivoDaApresentacao> resultado = await confirmacao.ConfirmarAsync(inscricao, arquivo,
            new ConfirmarEnvioDeDocumentoDaInscricaoCommand(cenario.ProcessoId, arquivo.Id, "\"etag\""), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await cenario.Processos.DidNotReceive().ObterVersaoAtualAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
        (await confirmacao.ResponderAsync(inscricao, arquivo, CancellationToken.None)).Resposta.IsSuccess.Should().BeTrue();
        await cenario.Documentos.Received(1).ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>());
        await cenario.Processos.Received(1).ObterVersaoAtualAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirmar_InscricaoEnviadaForaDoPrazo_Recusa()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.ComFormularioEnviado();
        cenario.RetificarPrazoDoFormulario(cenario.Laudo.FormularioCodigo, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1));
        ArquivoDaApresentacao arquivo = cenario.ArquivoPendente(inscricao);
        (Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens) resultado = await cenario.Confirmar(arquivo.Id);
        resultado.Resposta.Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        await cenario.Documentos.DidNotReceiveWithAnyArgs().TentarReivindicarConfirmacaoAsync(default, default!, default, default, default);
    }
}
