namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ConfirmarEnvioDoDocumentoAPublicarCommandHandlerTests
{
    private readonly CenarioDoDocumentoAPublicar _cenario = new CenarioDoDocumentoAPublicar().ComRascunhoComoDono();

    private Task<(Result<DocumentoAPublicarDto> Resposta, IEnumerable<object> Mensagens)> Confirmar(Guid id, string? etag) =>
        ConfirmarEnvioDoDocumentoAPublicarCommandHandler.Handle(new(_cenario.ProcessoId, id, etag, FaseId: null),
            _cenario.Bloqueio, _cenario.Alcances, _cenario.Documentos, _cenario.UnitOfWork, CancellationToken.None);

    [Fact]
    public async Task Handle_DocumentoInexistente_RecusaSemMensagens()
    {
        (Result<DocumentoAPublicarDto> resposta, IEnumerable<object> mensagens) = await Confirmar(Guid.CreateVersion7(), null);
        resposta.Error!.Code.Should().Be("DocumentoAPublicar.NaoEncontrado");
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DocumentoDeOutroProcesso_Recusa()
    {
        DocumentoAPublicar documento = CenarioDoDocumentoAPublicar.Pendente(Guid.CreateVersion7());
        _cenario.Documentos.ObterParaMutacaoAsync(documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        (Result<DocumentoAPublicarDto> resposta, IEnumerable<object> mensagens) = await Confirmar(documento.Id, "etag");
        resposta.Error!.Code.Should().Be("DocumentoAPublicar.NaoEncontrado");
        mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O anexo do resultado gerado pelo sistema não tem envio a confirmar, com a recusa de documento inexistente")]
    public async Task Handle_GeradoPeloSistema_RecusaComoInexistente()
    {
        DocumentoAPublicar gerado = _cenario.GeradoPeloSistema();
        (Result<DocumentoAPublicarDto> inexistente, _) = await Confirmar(Guid.CreateVersion7(), "etag");
        (Result<DocumentoAPublicarDto> resposta, IEnumerable<object> mensagens) = await Confirmar(gerado.Id, "etag");
        resposta.Error.Should().BeEquivalentTo(inexistente.Error);
        mensagens.Should().BeEmpty();
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ETagValido_GravaEPublicaPedidos()
    {
        DocumentoAPublicar documento = _cenario.PendenteSemObjetoEnviado();
        (Result<DocumentoAPublicarDto> resposta, IEnumerable<object> mensagens) = await Confirmar(documento.Id, "etag");
        resposta.Value!.Status.Codigo.Should().Be("EM_VERIFICACAO");
        PedidoDeVerificacaoDeArquivo pedido = mensagens.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle().Subject;
        pedido.ArquivoId.Should().Be(documento.Id);
        pedido.ETag.Should().Be("etag");
        pedido.Destino.Should().Be(DestinoDoResultado.DocumentosAPublicar);
        pedido.TamanhoMaximoBytes.Should().Be(DocumentoAPublicar.TamanhoMaximoBytes);
        mensagens.OfType<ConferirVerificacaoDoDocumentoAPublicar>().Should().ContainSingle().Which.DocumentoId.Should().Be(documento.Id);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ETagAusenteEEstadoInvalido_AcumulaRecusas()
    {
        DocumentoAPublicar documento = _cenario.PendenteSemObjetoEnviado();
        documento.EnviarParaVerificacao("etag");
        (Result<DocumentoAPublicarDto> resposta, IEnumerable<object> mensagens) = await Confirmar(documento.Id, null);
        resposta.Errors.Should().HaveCount(2);
        resposta.Errors.Should().Contain(e => e.Field == "etag" && e.Error.Code == CodigosDeValidacao.Obrigatorio);
        mensagens.Should().BeEmpty();
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Confirmar envio preserva ordem e nome guardados")]
    public async Task ConfirmarEnvio_ComApresentacaoGuardada_PreservaOrdemENome()
    {
        DocumentoAPublicar documento = _cenario.PendenteSemObjetoEnviado();
        documento.DefinirApresentacaoNoEdital(3, "Quadro de vagas");
        string nome = documento.ApresentacaoNoEdital!.Nome;
        (Result<DocumentoAPublicarDto> resposta, _) = await Confirmar(documento.Id, "etag");
        resposta.IsSuccess.Should().BeTrue();
        documento.ApresentacaoNoEdital!.Ordem.Should().Be(3);
        documento.ApresentacaoNoEdital.Nome.Should().Be(nome);
        _cenario.Documentos.DidNotReceiveWithAnyArgs().Atualizar(default!);
    }
}
