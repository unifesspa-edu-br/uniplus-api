namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ArquivosDoModeloHandlersTests
{
    private static readonly TimeProvider Relogio = CriarRelogio();
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IArquivoArmazenadoStorage _storage = Substitute.For<IArquivoArmazenadoStorage>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Iniciar_ModeloInexistente_RecusaAntesDoArmazenamento()
    {
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(
            new(Guid.NewGuid(), "PDF", "modelo"), _modelos, _storage, _unitOfWork, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlUploadAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Confirmar_ArquivoInexistente_RecusaAntesDoArmazenamento()
    {
        ModeloDeDocumento modelo = Preparar();
        (Result<Unifesspa.UniPlus.Configuracao.Application.DTOs.ArquivoDoModeloDto> resultado, _) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(
            new(modelo.Id, Guid.NewGuid()), _modelos, _storage, _unitOfWork, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
        await _storage.DidNotReceiveWithAnyArgs().ObterInfoAsync(default!, default);
    }

    [Fact]
    public async Task Retirar_ArquivoPendente_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        Result resultado = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
        await _storage.DidNotReceiveWithAnyArgs().RemoverAsync(default!, default);
    }

    [Fact]
    public async Task Acessar_ArquivoPendente_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _storage, Relogio, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default, default);
    }

    [Fact]
    public async Task Iniciar_FormatoLivre_GravaEnvio()
    {
        ModeloDeDocumento modelo = Preparar();
        _storage.GerarUrlUploadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), default).Returns("https://example.test/upload");
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, "PDF", "modelo"), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.TipoDeMidia.Should().Be("application/pdf");
        await _modelos.Received(1).AdicionarArquivoAsync(Arg.Any<ArquivoDoModeloDeDocumento>(), default);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Iniciar_FormatoConfirmado_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        Confirmado(modelo);
        Result<EnvioDeArquivoDoModeloDto> resultado = await IniciarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, "PDF", "modelo"), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlUploadAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Confirmar_ModeloInexistente_Recusa()
    {
        (Result<ArquivoDoModeloDto> resultado, _) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Confirmar_FormatoOcupado_RecusaAntesDaLeitura()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento pendente = Pendente(modelo);
        Confirmado(modelo);
        (Result<ArquivoDoModeloDto> resultado, _) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, pendente.Id), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        await _storage.DidNotReceiveWithAnyArgs().ObterInfoAsync(default!, default);
    }

    [Fact]
    public async Task Confirmar_EnvioValido_GravaCopiaSelada()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        PrepararPdf(arquivo);
        (Result<ArquivoDoModeloDto> resultado, _) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Id.Should().Be(arquivo.Id);
        await _storage.Received(1).SalvarConteudoSeladoAsync(arquivo.ChaveDaCopiaGravada, Arg.Any<byte[]>(), arquivo.TipoDeMidia, default);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retirar_UltimoDeModeloAtivo_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        modelo.Ativar(TimeProvider.System);
        Result resultado = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo);
    }

    [Fact]
    public async Task Retirar_Confirmado_AtualizaSemRemoverObjeto()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        Result resultado = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _unitOfWork, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(default);
        await _storage.DidNotReceiveWithAnyArgs().RemoverAsync(default!, default);
    }

    [Fact]
    public async Task Retirar_ModeloInexistente_Recusa()
    {
        Result resultado = await RetirarArquivoDoModeloCommandHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Acessar_Confirmado_GeraUrlDaCopiaSelada()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        _storage.GerarUrlLeituraAsync(arquivo.ObjectKeyConfirmado!, Arg.Any<TimeSpan>(), default).Returns("https://example.test/leitura");
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _storage, Relogio, default);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Url.Should().Be(new Uri("https://example.test/leitura"));
        await _storage.Received(1).GerarUrlLeituraAsync(arquivo.ObjectKeyConfirmado!, Arg.Any<TimeSpan>(), default);
    }

    [Fact]
    public async Task Acessar_Retirado_RetornaNaoEncontrado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        modelo.Retirar(arquivo, Relogio);
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _storage, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Acessar_ModeloInexistente_Recusa()
    {
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), _modelos, _storage, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Confirmar_ArquivoConfirmado_RecusaEstado()
    {
        ModeloDeDocumento modelo = Preparar();
        ArquivoDoModeloDeDocumento arquivo = Confirmado(modelo);
        (Result<ArquivoDoModeloDto> resultado, _) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id), _modelos, _storage, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.StatusInvalidoParaConfirmacao);
        await _storage.DidNotReceiveWithAnyArgs().ObterInfoAsync(default!, default);
    }

    [Fact]
    public async Task Retirar_ArquivoInexistente_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        Result resultado = await RetirarArquivoDoModeloCommandHandler.Handle(new(modelo.Id, Guid.NewGuid()), _modelos, _unitOfWork, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    [Fact]
    public async Task Acessar_ArquivoInexistente_Recusa()
    {
        ModeloDeDocumento modelo = Preparar();
        Result<AcessoArquivoDoModeloDto> resultado = await ObterAcessoArquivoDoModeloQueryHandler.Handle(new(modelo.Id, Guid.NewGuid()), _modelos, _storage, Relogio, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.ArquivoNaoEncontrado);
    }

    private void PrepararPdf(ArquivoDoModeloDeDocumento arquivo)
    {
        byte[] bytes = "%PDF-1.4\n%%EOF"u8.ToArray();
        _storage.ObterInfoAsync(arquivo.ObjectKey, default).Returns(new InfoObjetoArmazenado(bytes.Length, arquivo.TipoDeMidia));
        _storage.AbrirLeituraAsync(arquivo.ObjectKey, Arg.Any<long>(), default).Returns(_ => new MemoryStream(bytes));
    }

    private static ArquivoDoModeloDeDocumento Confirmado(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento arquivo = Pendente(modelo);
        modelo.RegistrarConfirmacao(arquivo, 42, "hash", Relogio);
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
