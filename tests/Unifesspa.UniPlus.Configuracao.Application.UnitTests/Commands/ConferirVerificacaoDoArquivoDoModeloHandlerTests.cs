namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ConferirVerificacaoDoArquivoDoModeloHandlerTests
{
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();

    [Fact]
    public async Task Handle_ArquivoEmVerificacao_RepublicaPedidoEAgendaConferencia()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        modelo.EnviarParaVerificacao(arquivo, "etag");
        _repository.ObterPorArquivoIdAsync(arquivo.Id, default).Returns(modelo);
        object[] mensagens = (await ConferirVerificacaoDoArquivoDoModeloHandler.Handle(new(arquivo.Id), _repository, default)).ToArray();
        mensagens.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle().Which.Should().Be(
            new PedidoDeVerificacaoDeArquivo(arquivo.Id, arquivo.ObjectKey, "etag", arquivo.ChaveDefinitivaPrevista,
                FormatoDoArquivo.Pdf, ArquivoDoModeloDeDocumento.TamanhoMaximoBytes, DestinoDoResultado.Configuracao));
        mensagens.OfType<ConferirVerificacaoDoArquivoDoModelo>().Should().ContainSingle().Which.ArquivoId.Should().Be(arquivo.Id);
    }

    [Fact]
    public async Task Handle_ArquivoConfirmado_NaoPublicaMensagens()
    {
        (ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) = CriarArquivo();
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), arquivo.ChaveDefinitivaPrevista);
        _repository.ObterPorArquivoIdAsync(arquivo.Id, default).Returns(modelo);
        (await ConferirVerificacaoDoArquivoDoModeloHandler.Handle(new(arquivo.Id), _repository, default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ArquivoInexistente_NaoPublicaMensagens() =>
        (await ConferirVerificacaoDoArquivoDoModeloHandler.Handle(new(Guid.NewGuid()), _repository, default)).Should().BeEmpty();

    private static (ModeloDeDocumento, ArquivoDoModeloDeDocumento) CriarArquivo()
    {
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
        return (modelo, modelo.IniciarEnvio("PDF", "modelo", CatalogoDeProtecaoDeTeste.Relogio(), TimeSpan.Zero).Value!);
    }
}
