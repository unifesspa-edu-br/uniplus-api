namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

public sealed class RemoverDocumentoAPublicarCommandHandlerTests
{
    private readonly CenarioDoDocumentoAPublicar _cenario = new CenarioDoDocumentoAPublicar().ComProcessoPublicadoComoDono();
    private static readonly TimeProvider Relogio = new RelogioFixo(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Handle_Confirmado_RemoveEMandaChaveDefinitiva()
    {
        DocumentoAPublicar documento = Preparar();
        documento.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        documento.RegistrarVerificado(10, new string('a', 64), Relogio.GetUtcNow(), documento.ChaveDefinitivaPrevista).Should().BeTrue();
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.IsSuccess.Should().BeTrue();
        _cenario.Documentos.Received(1).Remover(documento);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>().Which.Chaves.Should().Equal(documento.ObjectKeyConfirmado);
    }

    [Fact]
    public async Task Handle_EmVerificacao_MandaChavePrevista()
    {
        DocumentoAPublicar documento = Preparar();
        documento.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().ContainSingle().Which.Should().BeOfType<RemoverArquivosDosDocumentosRemovidos>().Which.Chaves.Should().Equal(documento.ChaveDefinitivaPrevista);
        _cenario.Documentos.Received(1).Remover(documento);
    }

    [Fact]
    public async Task Handle_Pendente_RemoveSemMensagem()
    {
        DocumentoAPublicar documento = Preparar();
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
        _cenario.Documentos.Received(1).Remover(documento);
    }

    [Fact]
    public async Task Handle_InexistenteOuDeOutroProcesso_DevolveMesmaRecusaSemAlterar()
    {
        DocumentoAPublicar outro = CenarioDoDocumentoAPublicar.Pendente(Guid.NewGuid());
        _cenario.Documentos.ObterParaMutacaoAsync(outro.Id, Arg.Any<CancellationToken>()).Returns(outro);
        (Result inexistente, IEnumerable<object> semMensagem) = await Remover(Guid.NewGuid());
        (Result alheio, IEnumerable<object> outraMensagem) = await Remover(outro.Id);
        inexistente.Error.Should().BeEquivalentTo(alheio.Error);
        inexistente.Error!.Code.Should().Be("DocumentoAPublicar.NaoEncontrado");
        semMensagem.Should().BeEmpty();
        outraMensagem.Should().BeEmpty();
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _cenario.Atos.DidNotReceiveWithAnyArgs().ListarDocumentosJaUsadosAsync(default, default!, default);
    }

    [Fact(DisplayName = "O anexo do resultado gerado pelo sistema não se remove por aqui, com a recusa de documento inexistente")]
    public async Task Handle_GeradoPeloSistema_RecusaComoInexistente()
    {
        DocumentoAPublicar gerado = _cenario.GeradoPeloSistema();
        (Result inexistente, _) = await Remover(Guid.NewGuid());
        (Result resposta, IEnumerable<object> mensagens) = await Remover(gerado.Id);
        resposta.Error.Should().BeEquivalentTo(inexistente.Error);
        mensagens.Should().BeEmpty();
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_CitadoPorAto_RecusaSemAlterar()
    {
        DocumentoAPublicar documento = Preparar();
        _cenario.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { documento.Id });
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.Error!.Code.Should().Be("DocumentoAPublicar.Publicado");
        mensagens.Should().BeEmpty();
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_QualquerDocumento_TravaRascunhoProcessoEDocumentoNessaOrdem()
    {
        DocumentoAPublicar documento = Preparar();
        await Remover(documento.Id);
        Received.InOrder(() =>
        {
            _ = _cenario.Rascunhos.ObterParaMutacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public void Mensagem_IdentidadeEEspera_PreservamEntregaAgendada()
    {
        Envelope envelope = new(new RemoverArquivosDosDocumentosRemovidos(["chave"]));
        envelope.SetMessageType<RemoverArquivosDosDocumentosRemovidos>();
        envelope.MessageType.Should().Be("Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos.RemoverArquivosDoRascunhoExcluido");
        RemoverArquivosDosDocumentosRemovidos.Atraso.Should().Be(TimeSpan.FromDays(3));
    }

    private DocumentoAPublicar Preparar()
    {
        DocumentoAPublicar documento = _cenario.PendenteSemObjetoEnviado();
        _cenario.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        return documento;
    }

    private Task<(Result Resposta, IEnumerable<object> Mensagens)> Remover(Guid id) => RemoverDocumentoAPublicarCommandHandler.Handle(
        new(_cenario.ProcessoId, id, FaseId: null), _cenario.Bloqueio, _cenario.Alcances, _cenario.Documentos, _cenario.Atos,
        _cenario.UnitOfWork, CancellationToken.None);
}
