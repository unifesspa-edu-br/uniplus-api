namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConfirmacaoDoArquivoDoModeloTests
{
    [Fact]
    public async Task Confirmar_EtagAusenteEFormatoOcupado_AcumulaRecusasSemPublicar()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento primeiro = modelo.IniciarEnvio("PDF", "a", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.Zero).Value!;
        ArquivoDoModeloDeDocumento segundo = modelo.IniciarEnvio("PDF", "b", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(primeiro, "etag");
        IModeloDeDocumentoRepository repository = Substitute.For<IModeloDeDocumentoRepository>();
        repository.ObterPorIdAsync(modelo.Id, default).Returns(modelo);
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, segundo.Id, null), repository, unitOfWork, default);
        resultado.Errors.Should().Contain(e => e.Field == "etag");
        resultado.Errors.Should().Contain(e => e.Error.Code == ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        mensagens.Should().BeEmpty();
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(default);
    }
}
