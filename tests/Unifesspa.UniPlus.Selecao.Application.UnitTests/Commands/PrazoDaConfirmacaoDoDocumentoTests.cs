namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrazoDaConfirmacaoDoDocumentoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Confirmar_AposInicioNaFronteiraDoPrazo_ConferePrazoAtual(int microssegundos, bool aceita)
    {
        DateTimeOffset fim = DivulgacaoDeTeste.DentroDoPeriodo.AddMinutes(1);
        FakeTimeProvider relogio = new(fim.AddMinutes(-1));
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, fim);
        (ArquivoDaApresentacao arquivo, ApresentacaoDaCorrecaoPendente apresentacao) = await IniciarAsync(inscricao, relogio);
        relogio.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromMicroseconds(microssegundos));
        Result<ArquivoDaApresentacao> resultado = await ConfirmarAsync(inscricao, arquivo, apresentacao, relogio);
        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita) resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        if (!aceita) await _cenario.Documentos.DidNotReceiveWithAnyArgs().TentarReivindicarConfirmacaoAsync(default, default!, default, default, default);
    }

    private async Task<(ArquivoDaApresentacao, ApresentacaoDaCorrecaoPendente)> IniciarAsync(Inscricao inscricao, FakeTimeProvider relogio)
    {
        ArquivoDaApresentacao? arquivo = null;
        ApresentacaoDaCorrecaoPendente? apresentacao = null;
        _cenario.Documentos.When(x => x.AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>()))
            .Do(x => arquivo = x.Arg<ArquivoDaApresentacao>());
        _cenario.Documentos.When(x => x.AdicionarDocumentoDaCorrecaoAsync(Arg.Any<ApresentacaoDaCorrecaoPendente>(), Arg.Any<CancellationToken>()))
            .Do(x => apresentacao = x.Arg<ApresentacaoDaCorrecaoPendente>());
        (await _cenario.Iniciar(_cenario.Laudo, agora: relogio.GetUtcNow())).IsSuccess.Should().BeTrue();
        _cenario.Documentos.ListarDocumentosDaCorrecaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([apresentacao!]);
        return (arquivo!, apresentacao!);
    }

    private async Task<Result<ArquivoDaApresentacao>> ConfirmarAsync(Inscricao inscricao, ArquivoDaApresentacao arquivo,
        ApresentacaoDaCorrecaoPendente apresentacao, FakeTimeProvider relogio)
    {
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id, CancellationToken.None);
        Guid preenchimento = correcoes.Todas.Single(c => c.Id == apresentacao.CorrecaoPendenteId).PreenchimentoId;
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [preenchimento] = _cenario.Laudo.FormularioCodigo.Valor });
        ConfirmacaoDoEnvioDeDocumento confirmacao = new(_cenario.Inscricoes, _cenario.Documentos,
            new DocumentosEnviadosDaInscricao(_cenario.Documentos, _cenario.Correcoes, _cenario.ResolverPermissao()),
            Options.Create(new ReconciliacaoDaVerificacaoOptions()), relogio);
        return await confirmacao.ConfirmarAsync(inscricao, arquivo, new ConfirmarEnvioDeDocumentoDaInscricaoCommand(_cenario.ProcessoId, arquivo.Id, "\"etag\""), CancellationToken.None);
    }
}
