namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ArquivosDoModeloHandlersTests
{
    private static readonly TimeProvider Relogio = CriarRelogio();
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IArmazenamentoDosArquivosVerificados _envio = Substitute.For<IArmazenamentoDosArquivosVerificados>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Iniciar_ModeloInexistente_RecusaAntesDoArmazenamento()
    {
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(
            new(Guid.NewGuid(), "PDF", "modelo"), _modelos, _envio, _unitOfWork, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
        await _envio.DidNotReceiveWithAnyArgs().GerarUrlDeEnvioAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Confirmar_ArquivoInexistente_RecusaAntesDoArmazenamento()
    {
        ModeloDeDocumento modelo = Preparar();
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(
            new(modelo.Id, Guid.NewGuid(), "etag"), _modelos, _unitOfWork, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Retirar_ArquivoPendente_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        (Result resultado, IEnumerable<object> mensagens) = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Acessar_ArquivoPendente_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _envio, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
        await _envio.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Iniciar_FormatoLivre_GravaEnvio()
    {
        ModeloDeDocumento modelo = Preparar();
        _envio.GerarUrlDeEnvioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), default).Returns("https://example.test/upload");
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, "PDF", "modelo"), _modelos, _envio, _unitOfWork, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.TipoDeMidia.Should().Be("application/pdf");
        ArquivoDoModeloDeDocumento arquivo = modelo.Arquivos.Single();
        await _envio.Received(1).GerarUrlDeEnvioAsync(arquivo.ObjectKey, arquivo.TipoDeMidia, Arg.Any<TimeSpan>(), default);
        await _modelos.Received(1).AdicionarArquivoAsync(Arg.Any<ArquivoDoModeloDeDocumento>(), default);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Iniciar_FormatoConfirmado_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        Confirmado(modelo);
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, "PDF", "modelo"), _modelos, _envio, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        await _envio.DidNotReceiveWithAnyArgs().GerarUrlDeEnvioAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Confirmar_ModeloInexistente_Recusa()
    {
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid(), "etag"), _modelos, _unitOfWork, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Confirmar_FormatoOcupado_RecusaAntesDaLeitura()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento pendente = Pendente(modelo);
        Confirmado(modelo);
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, pendente.Id, "etag"), _modelos, _unitOfWork, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
    }

    [Fact]
    public async Task Confirmar_EnvioValido_SolicitaVerificacao()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id, "etag"), _modelos, _unitOfWork, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Id.Should().Be(arquivo.Id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.EmVerificacao);
        PedidoDeVerificacaoDeArquivo pedido = mensagens.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle().Subject;
        pedido.Should().Be(new PedidoDeVerificacaoDeArquivo(arquivo.Id, arquivo.ObjectKey, "etag",
            arquivo.ChaveDefinitivaPrevista, FormatoDoArquivo.Pdf, 10 * 1024 * 1024, DestinoDoResultado.Configuracao));
        mensagens.OfType<ConferirVerificacaoDoArquivoDoModelo>().Should().ContainSingle().Which.ArquivoId.Should().Be(arquivo.Id);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retirar_UltimoDeModeloAtivo_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        modelo.Ativar(TimeProvider.System);
        (Result resultado, IEnumerable<object> mensagens) = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo);
    }

    [Fact]
    public async Task Retirar_Confirmado_AgendaRemocaoDoDefinitivo()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        (Result resultado, IEnumerable<object> mensagens) = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
        mensagens.OfType<RemoverArquivoDoModelo>().Should().ContainSingle().Which.ChaveDefinitiva.Should().Be(arquivo.ObjectKeyConfirmado);
    }

    [Fact]
    public async Task Retirar_ModeloInexistente_Recusa()
    {
        (Result resultado, IEnumerable<object> mensagens) = await RetirarArquivoDoModeloCommandHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Acessar_Confirmado_GeraUrlDaCopiaSelada()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        _envio.GerarUrlDeLeituraAsync(arquivo.ObjectKeyConfirmado!, arquivo.NomeArquivo, Arg.Any<TimeSpan>(), default).Returns("https://example.test/leitura");
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _envio, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Url.Should().Be(new Uri("https://example.test/leitura"));
        await _envio.Received(1).GerarUrlDeLeituraAsync(arquivo.ObjectKeyConfirmado!, arquivo.NomeArquivo, Arg.Any<TimeSpan>(), default);
    }

    [Fact]
    public async Task Acessar_Retirado_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        modelo.Retirar(arquivo, Relogio);
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _envio, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Acessar_ModeloInexistente_Recusa()
    {
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _modelos, _envio, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Confirmar_ArquivoConfirmado_RecusaEstado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id, "etag"), _modelos, _unitOfWork, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao);
    }

    [Fact]
    public async Task Retirar_ArquivoInexistente_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        (Result resultado, IEnumerable<object> mensagens) = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, Guid.NewGuid()), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Acessar_ArquivoInexistente_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, Guid.NewGuid()), _modelos, _envio, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Acessar_ArquivoEmVerificacaoOuRecusado_Recusa(bool recusado)
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        modelo.EnviarParaVerificacao(arquivo, "etag");
        if (recusado) modelo.RegistrarResultadoDaVerificacao(arquivo.Id, MotivoDeRecusaDoArquivo.PdfComSenha);
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _envio, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
        await _envio.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Remover_ArquivoRetirado_RemoveChaveDefinitiva()
    {
        await RemoverArquivoDoModeloHandler.Handle(new("configuracao/definitivo"), _envio, default);
        await _envio.Received(1).RemoverAsync("configuracao/definitivo", default);
    }

    private static ArquivoDoModeloDeDocumento Confirmado(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return arquivo;
    }

    private static TimeProvider CriarRelogio()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        return relogio;
    }

    private ModeloDeDocumento Preparar()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        _modelos.ObterPorIdAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        _modelos.ObterPorIdParaLeituraAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        return modelo;
    }

    private static ArquivoDoModeloDeDocumento Pendente(ModeloDeDocumento modelo) =>
        modelo.IniciarEnvio("PDF", "modelo", Relogio, TimeSpan.FromMinutes(1)).Value!;
}
