namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConflitoDeFormatoDoArquivoDoModeloTests
{
    [Fact]
    public async Task Confirmar_FormatoOcupadoNaGravacao_DescartaAlteracoesESemMensagens()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "arquivo", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.Zero).Value!;
        IModeloDeDocumentoRepository repository = Substitute.For<IModeloDeDocumentoRepository>();
        repository.ObterPorIdAsync(modelo.Id, default).Returns(modelo);
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SalvarAlteracoesAsync(default).ThrowsAsync(ViolacaoDeFormato());
        (Result<ArquivoDoModeloDto> resultado, IEnumerable<object> mensagens) = await ConfirmarEnvioDeArquivoDoModeloCommandHandler.Handle(new(modelo.Id, arquivo.Id, "etag"), repository, unitOfWork, default);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(e => e.Error.Code == ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        mensagens.Should().BeEmpty();
        unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private static DbUpdateException ViolacaoDeFormato() => new("violação de formato", new PostgresException(
        "violação de formato", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation,
        constraintName: RestricoesDoBanco.ArquivoDoModeloFormatoOcupado));
}
