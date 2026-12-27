namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public sealed class ConferirVerificacaoDoDocumentoAPublicarHandlerTests
{
    private readonly IDocumentoAPublicarRepository _repository = Substitute.For<IDocumentoAPublicarRepository>();

    [Fact]
    public async Task Handle_DocumentoEmVerificacao_RepublicaPedidoEAgendaConferencia()
    {
        DocumentoAPublicar documento = CriarDocumento();
        documento.EnviarParaVerificacao("etag");
        ConferirVerificacaoDoDocumentoAPublicar mensagem = new(documento.Id);
        object[] mensagens = (await ConferirVerificacaoDoDocumentoAPublicarHandler.Handle(mensagem, _repository, default)).ToArray();
        mensagens.Should().HaveCount(2);
        mensagens.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle().Which.Should().Be(
            new PedidoDeVerificacaoDeArquivo(documento.Id, documento.ObjectKey, "etag", documento.ChaveDefinitivaPrevista,
                FormatoDoArquivo.Pdf, DocumentoAPublicar.TamanhoMaximoBytes, DestinoDoResultado.DocumentosAPublicar));
        mensagens.OfType<ConferirVerificacaoDoDocumentoAPublicar>().Should().ContainSingle().Which.Should().Be(mensagem);
    }

    [Theory]
    [InlineData(StatusArquivoEnviado.Pendente)]
    [InlineData(StatusArquivoEnviado.Confirmado)]
    [InlineData(StatusArquivoEnviado.Recusado)]
    [InlineData(StatusArquivoEnviado.ReenvioNecessario)]
    public async Task Handle_DocumentoForaDeVerificacao_NaoPublicaMensagens(StatusArquivoEnviado situacao)
    {
        DocumentoAPublicar documento = CriarDocumento();
        if (situacao != StatusArquivoEnviado.Pendente) documento.EnviarParaVerificacao("etag");
        if (situacao == StatusArquivoEnviado.Confirmado)
            documento.RegistrarVerificado(42, new string('a', 64), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), documento.ChaveDefinitivaPrevista);
        if (situacao == StatusArquivoEnviado.Recusado) documento.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha);
        if (situacao == StatusArquivoEnviado.ReenvioNecessario) documento.RegistrarReenvioNecessario();
        documento.Situacao.Should().Be(situacao);
        (await ConferirVerificacaoDoDocumentoAPublicarHandler.Handle(new(documento.Id), _repository, default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DocumentoInexistente_NaoPublicaMensagens() =>
        (await ConferirVerificacaoDoDocumentoAPublicarHandler.Handle(new(Guid.NewGuid()), _repository, default)).Should().BeEmpty();

    [Fact]
    public async Task Handle_ListaAssinadaEmVerificacao_PedeAComparacaoComOPdfGerado()
    {
        DocumentoAPublicar gerado = DocumentoAPublicar.IniciarGerado(Guid.NewGuid(), "Anexo I", FormatoDeDocumento.Pdf, DateTimeOffset.UtcNow);
        gerado.RegistrarGerado(2048, new string('b', 64), DateTimeOffset.UtcNow);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag");
        _repository.ObterPorIdAsync(assinado.Id, default).Returns(assinado);
        _repository.ObterPorIdAsync(gerado.Id, default).Returns(gerado);

        object[] mensagens = [.. await ConferirVerificacaoDoDocumentoAPublicarHandler.Handle(new(assinado.Id), _repository, default)];

        mensagens.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle()
            .Which.InicioEsperado.Should().Be(new InicioEsperado(2048, new string('b', 64)));
    }

    private DocumentoAPublicar CriarDocumento()
    {
        DocumentoAPublicar documento = CenarioDoDocumentoAPublicar.Pendente(Guid.NewGuid());
        _repository.ObterPorIdAsync(documento.Id, default).Returns(documento);
        return documento;
    }
}
