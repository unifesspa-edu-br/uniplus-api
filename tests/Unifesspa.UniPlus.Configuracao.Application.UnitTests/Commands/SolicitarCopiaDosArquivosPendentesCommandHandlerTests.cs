namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class SolicitarCopiaDosArquivosPendentesCommandHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();

    [Fact]
    public async Task Handle_ArquivosPendentes_DevolveUmEventoPorArquivo()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        ArquivoDoModeloDeDocumento pdf = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento docx = Confirmar(modelo, "DOCX");
        modelo.Ativar(TimeProvider.System);
        modelo.ClearDomainEvents();
        _repository.ListarAtivosComCopiaPendenteAsync(default).Returns(new[] { modelo });

        (Result resultado, IEnumerable<object> mensagens) = await ExecutarAsync();

        resultado.IsSuccess.Should().BeTrue();
        mensagens.Cast<CopiaDoArquivoDoModeloSolicitadaEvent>().Select(e => e.ArquivoId).Should().BeEquivalentTo([pdf.Id, docx.Id]);
        modelo.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_SemPendencias_DevolveListaVazia()
    {
        _repository.ListarAtivosComCopiaPendenteAsync(default).Returns(Array.Empty<ModeloDeDocumento>());
        (Result resultado, IEnumerable<object> mensagens) = await ExecutarAsync();
        resultado.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    private Task<(Result Resposta, IEnumerable<object> Mensagens)> ExecutarAsync() =>
        SolicitarCopiaDosArquivosPendentesCommandHandler.Handle(new(), _repository, TimeProvider.System, NullLogger.Instance, default);

    private static ArquivoDoModeloDeDocumento Confirmar(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", TimeProvider.System, TimeSpan.FromHours(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), TimeProvider.System.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return arquivo;
    }
}
