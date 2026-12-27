namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandlerTests
{
    private readonly IDocumentoAPublicarRepository _repository = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly DateTimeOffset _agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "O resultado do assinado trava o processo antes de ler o arquivo")]
    public async Task Handle_Assinado_TravaProcessoAntesDoArquivo()
    {
        Guid arquivoId = Guid.NewGuid();
        Guid processoId = Guid.NewGuid();
        _repository.ObterProcessoDoAssinadoAsync(arquivoId, default).Returns(processoId);
        await ExecutarAsync(Verificado(arquivoId));
        Received.InOrder(() =>
        {
            _ = _processos.TravarParaLeituraAsync(processoId, default);
            _ = _repository.ObterParaMutacaoAsync(arquivoId, default);
        });
    }

    [Fact(DisplayName = "O resultado de outro arquivo não trava o processo")]
    public async Task Handle_OutraFinalidade_NaoTravaProcesso()
    {
        DocumentoAPublicar documento = CriarDocumento();
        await ExecutarAsync(Verificado(documento.Id));
        await _processos.DidNotReceiveWithAnyArgs().TravarParaLeituraAsync(default, default);
        await _repository.Received(1).ObterParaMutacaoAsync(documento.Id, default);
    }

    [Fact]
    public async Task Handle_Verificado_ConfirmaDocumento()
    {
        DocumentoAPublicar documento = CriarDocumento();
        (await ExecutarAsync(Verificado(documento.Id))).Should().BeEmpty();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Confirmado);
        documento.TamanhoBytes.Should().Be(42);
        documento.HashSha256.Should().Be(new string('a', 64));
        documento.ConfirmadoEm.Should().Be(_agora);
        documento.ObjectKeyConfirmado.Should().Be(documento.ChaveDefinitivaPrevista);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Theory]
    [InlineData(MotivoDaRecusa.TamanhoExcedido, MotivoDeRecusaDoArquivo.TamanhoExcedido)]
    [InlineData(MotivoDaRecusa.FormatoNaoCorresponde, MotivoDeRecusaDoArquivo.FormatoNaoCorresponde)]
    [InlineData(MotivoDaRecusa.PdfComSenha, MotivoDeRecusaDoArquivo.PdfComSenha)]
    [InlineData(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca, MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca)]
    [InlineData(MotivoDaRecusa.OriginalNaoCorresponde, MotivoDeRecusaDoArquivo.NaoEOArquivoGerado)]
    [InlineData(MotivoDaRecusa.OriginalSemAcrescimo, MotivoDeRecusaDoArquivo.SemAssinatura)]
    public async Task Handle_Recusado_RegistraMotivo(MotivoDaRecusa motivo, MotivoDeRecusaDoArquivo esperado)
    {
        DocumentoAPublicar documento = CriarDocumento();
        await ExecutarAsync(new(documento.Id, VeredictoDaVerificacao.Recusado, motivo, null, null, null));
        documento.Situacao.Should().Be(StatusArquivoEnviado.Recusado);
        documento.MotivoDaRecusa.Should().Be(esperado);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ReenvioNecessario_EncerraDocumento()
    {
        DocumentoAPublicar documento = CriarDocumento();
        await ExecutarAsync(new(documento.Id, VeredictoDaVerificacao.ReenvioNecessario, MotivoDaRecusa.NaoSeAplica, null, null, null));
        documento.Situacao.Should().Be(StatusArquivoEnviado.ReenvioNecessario);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ResultadoRepetido_PreservaPrimeiroResultado()
    {
        DocumentoAPublicar documento = CriarDocumento();
        await ExecutarAsync(Verificado(documento.Id));
        (await ExecutarAsync(new(documento.Id, VeredictoDaVerificacao.Recusado, MotivoDaRecusa.PdfComSenha, null, null, null))).Should().BeEmpty();
        documento.Situacao.Should().Be(StatusArquivoEnviado.Confirmado);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_DocumentoInexistente_IgnoraResultado()
    {
        (await ExecutarAsync(Verificado(Guid.NewGuid()))).Should().BeEmpty();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_ResultadoMalformado_Rejeita()
    {
        Guid id = Guid.NewGuid();
        ResultadoDaVerificacaoDeArquivo resultado = Verificado(id) with { TamanhoBytes = null };
        Func<Task> acao = async () => await ExecutarAsync(resultado);
        await acao.Should().ThrowAsync<ResultadoDaVerificacaoInvalidoException>();
        await _repository.DidNotReceive().ObterParaMutacaoAsync(Arg.Any<Guid>(), default);
    }

    [Theory]
    [InlineData(true, StatusArquivoEnviado.Confirmado)]
    [InlineData(false, StatusArquivoEnviado.ReenvioNecessario)]
    public async Task Handle_ListaAssinadaVerificada_SoConfirmaQuandoComparada(bool comparada, StatusArquivoEnviado esperada)
    {
        DocumentoAPublicar gerado = DocumentoAPublicar.IniciarGerado(Guid.NewGuid(), "Anexo I", FormatoDeDocumento.Pdf, _agora);
        gerado.RegistrarGerado(2048, new string('b', 64), _agora);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag");
        _repository.ObterParaMutacaoAsync(assinado.Id, default).Returns(assinado);

        await ExecutarAsync(Verificado(assinado.Id) with { InicioConferido = comparada });

        assinado.Situacao.Should().Be(esperada);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    private DocumentoAPublicar CriarDocumento()
    {
        DocumentoAPublicar documento = CenarioDoDocumentoAPublicar.Pendente(Guid.NewGuid());
        documento.EnviarParaVerificacao("etag");
        _repository.ObterParaMutacaoAsync(documento.Id, default).Returns(documento);
        return documento;
    }

    private Task<IEnumerable<object>> ExecutarAsync(ResultadoDaVerificacaoDeArquivo resultado)
    {
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_agora);
        return RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler.Handle(resultado, _repository, _processos, _unitOfWork, clock, NullLogger.Instance, default);
    }

    private static ResultadoDaVerificacaoDeArquivo Verificado(Guid id) =>
        new(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, new string('a', 64), 42, FormatoDoArquivo.Pdf);
}
