namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ResultadoDaVerificacaoDoArquivoDadosInvalidosTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_VerificadoSemHash_RecusaAntesDeConsultarRepositorio(string? hash)
    {
        IDocumentoDaInscricaoRepository repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
        IArquivosAApagarRepository arquivosAApagar = Substitute.For<IArquivosAApagarRepository>();
        ResultadoDaVerificacaoDeArquivo resultado = new(
            Guid.CreateVersion7(), VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, hash, 2048L, FormatoDoArquivo.Pdf);
        Func<Task> acao = () => RegistrarResultadoDaVerificacaoDoArquivoHandler.Handle(resultado, repositorio, arquivosAApagar,
            Substitute.For<IUnitOfWork>(), new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), NullLogger.Instance, CancellationToken.None);

        await acao.Should().ThrowAsync<ResultadoDaVerificacaoInvalidoException>();
        repositorio.ReceivedCalls().Should().BeEmpty();
        arquivosAApagar.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, FormatoDoArquivo.Pdf)]
    [InlineData(2048L, null)]
    [InlineData(2048L, (FormatoDoArquivo)999)]
    public async Task Handle_VerificadoSemTamanhoOuFormatoConhecido_Recusa(long? tamanho, FormatoDoArquivo? formato)
    {
        ResultadoDaVerificacaoDeArquivo resultado = new(
            Guid.CreateVersion7(), VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, new string('b', 64), tamanho, formato);
        Func<Task> acao = () => Registrar(resultado);

        await acao.Should().ThrowAsync<ResultadoDaVerificacaoInvalidoException>();
    }

    [Theory]
    [InlineData(MotivoDaRecusa.NaoSeAplica)]
    [InlineData((MotivoDaRecusa)999)]
    public async Task Handle_RecusadoSemMotivoConhecido_Recusa(MotivoDaRecusa motivo)
    {
        ResultadoDaVerificacaoDeArquivo resultado = new(
            Guid.CreateVersion7(), VeredictoDaVerificacao.Recusado, motivo, null, null, null);
        Func<Task> acao = () => Registrar(resultado);

        await acao.Should().ThrowAsync<ResultadoDaVerificacaoInvalidoException>();
    }

    private static Task Registrar(ResultadoDaVerificacaoDeArquivo resultado) =>
        RegistrarResultadoDaVerificacaoDoArquivoHandler.Handle(resultado,
            Substitute.For<IDocumentoDaInscricaoRepository>(), Substitute.For<IArquivosAApagarRepository>(), Substitute.For<IUnitOfWork>(),
            new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), NullLogger.Instance, CancellationToken.None);
}
