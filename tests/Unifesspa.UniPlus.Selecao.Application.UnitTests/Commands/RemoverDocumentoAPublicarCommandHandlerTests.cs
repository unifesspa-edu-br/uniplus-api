namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

public sealed class RemoverDocumentoAPublicarCommandHandlerTests
{
    private readonly Guid _processo = Guid.NewGuid();
    private readonly IRascunhoDeProcessoSeletivoRepository _rascunhos = Substitute.For<IRascunhoDeProcessoSeletivoRepository>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IDocumentoAPublicarRepository _documentos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private static readonly TimeProvider Relogio = new RelogioFixo(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Handle_Confirmado_RemoveEMandaChaveDefinitiva()
    {
        DocumentoAPublicar documento = Preparar();
        documento.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        documento.RegistrarVerificado(10, new string('a', 64), Relogio.GetUtcNow(), documento.ChaveDefinitivaPrevista).Should().BeTrue();
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.IsSuccess.Should().BeTrue();
        _documentos.Received(1).Remover(documento);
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
        _documentos.Received(1).Remover(documento);
    }

    [Fact]
    public async Task Handle_Pendente_RemoveSemMensagem()
    {
        DocumentoAPublicar documento = Preparar();
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
        _documentos.Received(1).Remover(documento);
    }

    [Fact]
    public async Task Handle_InexistenteOuDeOutroProcesso_DevolveMesmaRecusaSemAlterar()
    {
        DocumentoAPublicar outro = Criar(Guid.NewGuid());
        _documentos.ObterParaMutacaoAsync(outro.Id, Arg.Any<CancellationToken>()).Returns(outro);
        (Result inexistente, IEnumerable<object> semMensagem) = await Remover(Guid.NewGuid());
        (Result alheio, IEnumerable<object> outraMensagem) = await Remover(outro.Id);
        inexistente.Error.Should().BeEquivalentTo(alheio.Error);
        inexistente.Error!.Code.Should().Be("DocumentoAPublicar.NaoEncontrado");
        semMensagem.Should().BeEmpty();
        outraMensagem.Should().BeEmpty();
        _documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        await _atos.DidNotReceiveWithAnyArgs().ListarDocumentosJaUsadosAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_CitadoPorAto_RecusaSemAlterar()
    {
        DocumentoAPublicar documento = Preparar();
        _atos.ListarDocumentosJaUsadosAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { documento.Id });
        (Result resposta, IEnumerable<object> mensagens) = await Remover(documento.Id);
        resposta.Error!.Code.Should().Be("DocumentoAPublicar.Publicado");
        mensagens.Should().BeEmpty();
        _documentos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_QualquerDocumento_TravaRascunhoProcessoEDocumentoNessaOrdem()
    {
        DocumentoAPublicar documento = Preparar();
        await Remover(documento.Id);
        Received.InOrder(() =>
        {
            _ = _rascunhos.ObterParaMutacaoAsync(_processo, Arg.Any<CancellationToken>());
            _ = _processos.TravarAsync(_processo, Arg.Any<CancellationToken>());
            _ = _documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>());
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
        DocumentoAPublicar documento = Criar(_processo);
        _documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        _atos.ListarDocumentosJaUsadosAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        return documento;
    }

    private static DocumentoAPublicar Criar(Guid processo) => DocumentoAPublicar.IniciarPendente(processo,
        FinalidadeDoDocumento.AnexoDoEdital, "Anexo", TiposDeMidiaDeArquivo.Pdf, Relogio, TimeSpan.FromMinutes(15)).Value!;

    private Task<(Result Resposta, IEnumerable<object> Mensagens)> Remover(Guid id) => RemoverDocumentoAPublicarCommandHandler.Handle(
        new(_processo, id), _rascunhos, _processos, _documentos, _atos, _unidade, CancellationToken.None);

}
