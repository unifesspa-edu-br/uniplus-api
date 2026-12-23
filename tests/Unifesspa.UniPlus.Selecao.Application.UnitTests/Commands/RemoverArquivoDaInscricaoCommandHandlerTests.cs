namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A retirada preserva o arquivo enviado e respeita acesso, prazo e revisão.
/// </summary>
public sealed class RemoverArquivoDaInscricaoCommandHandlerTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact(DisplayName = "Remover o arquivo pendente do rascunho apaga o registro e não agenda nada: o bucket de envio expira sozinho")]
    public async Task Remover_Rascunho_ApagaRegistroSemAgendarLimpeza()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);

        Result resultado = await _cenario.Remover(arquivo.Id);

        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, true, Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await _cenario.Armazenamento.DidNotReceive().RemoverDefinitivoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _cenario.ArquivosAApagar.DidNotReceive().AgendarLimpezaAsync(arquivo.ObjectKey, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _cenario.ArquivosAApagar.DidNotReceive().AgendarLimpezaAsync(arquivo.ChaveDefinitivaPrevista, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remover_FormularioEnviado_MarcaRetiradaSemApagarArquivo()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        ApresentacaoDeDocumento apresentacao = (await _cenario.Documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value))!;
        CorrecoesDaInscricao correcoes = new(inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal)
        { [_cenario.Laudo.FormularioCodigo.Valor] = apresentacao.PreenchimentoId }, []);
        _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);

        Result resultado = await _cenario.Remover(arquivo.Id);

        resultado.IsSuccess.Should().BeTrue();
        correcoes.Todas.Should().ContainSingle().Which.ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivo.Id);
        await _cenario.Documentos.DidNotReceive().RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await _cenario.Correcoes.Received(1).GravarAsync(correcoes, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remover_ArquivoDaCorrecao_ApagaRegistro()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        CorrecaoPendente correcao = correcoes.DoFormulario(_cenario.Laudo.FormularioCodigo.Valor, inscricao.Formulario);
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            inscricao.Id, _cenario.Laudo, "application/pdf", 2048, DivulgacaoDeTeste.Relogio, PrazosDoArquivoEnviado.Envio).Value!;
        _cenario.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        _cenario.Documentos.ListarDocumentosDaCorrecaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([documento]);
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [correcao.PreenchimentoId] = _cenario.Laudo.FormularioCodigo.Valor });
        (await _cenario.Remover(arquivo.Id)).IsSuccess.Should().BeTrue();
        await _cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await _cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remover_FormularioForaDoPrazo_Recusa()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1));
        (await _cenario.Remover(arquivo.Id)).Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        await _cenario.Documentos.DidNotReceive().RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remover_ArquivoSolto_Recusa()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        ApresentacaoDeDocumento apresentacao = (await _cenario.Documentos.ObterApresentacaoAsync(arquivo.ApresentacaoId!.Value))!;
        arquivo.Retirar(apresentacao);
        (await _cenario.Remover(arquivo.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Remover_OutraPessoa_RecusaAntesDeLerArquivoECorrecoes()
    {
        _cenario.Rascunho();
        (await _cenario.Remover(Guid.NewGuid(), _cenario.Usuario("outra-conta"))).Error!.Code.Should().Be(InscricaoErrorCodes.DonoDivergente);
        await _cenario.Consultas.DidNotReceiveWithAnyArgs().ObterPorIdECpfEContaAsync(default, default!, default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ObterArquivoAsync(default, default);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Remover_FormularioEnviadoComRevisaoPerdida_NaoMarcaRetirada()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        _cenario.Inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(false);
        (await _cenario.Remover(arquivo.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
    }

    [Fact(DisplayName = "Inscrição que virou envio ou cancelamento durante a remoção não perde o arquivo")]
    public async Task Remover_InscricaoAlterada_NaoApaga()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        _cenario.Inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, true, Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await _cenario.Remover(arquivo.Id);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Documentos.DidNotReceive().RemoverArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        await _cenario.Armazenamento.DidNotReceive().RemoverDefinitivoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
