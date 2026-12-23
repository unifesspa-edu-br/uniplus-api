namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class EstadoDoDocumentoAPublicarNaListaTests
{
    [Theory]
    [InlineData(StatusArquivoEnviado.Pendente, "PENDENTE", "Pendente", null, null)]
    [InlineData(StatusArquivoEnviado.EmVerificacao, "EM_VERIFICACAO", "Em verificação", null, "Arquivo em verificação. Isso costuma levar poucos segundos.")]
    [InlineData(StatusArquivoEnviado.Confirmado, "CONFIRMADO", "Confirmado", null, null)]
    [InlineData(StatusArquivoEnviado.Recusado, "RECUSADO", "Recusado", "PDF_COM_SENHA", "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    [InlineData(StatusArquivoEnviado.ReenvioNecessario, "REENVIO_NECESSARIO", "Reenvio necessário", null, "Não recebemos este arquivo. Envie-o novamente.")]
    public async Task Handle_EstadosDoDocumento_ProjetaEstadoEMensagem(
        StatusArquivoEnviado estado, string codigo, string rotulo, string? motivo, string? mensagem)
    {
        DocumentoAPublicar documento = Criar(estado);
        DocumentoAPublicarDto item = await Listar(documento);
        item.Status.Codigo.Should().Be(codigo);
        item.Status.Rotulo.Should().Be(rotulo);
        item.MotivoDaRecusa.Should().Be(motivo);
        item.Mensagem.Should().Be(mensagem);
    }

    [Theory]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido, "TAMANHO_EXCEDIDO", "Este arquivo passa do tamanho máximo de 20 MB para este documento. Envie um arquivo menor.")]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, "FORMATO_NAO_CORRESPONDE", "O conteúdo deste arquivo não corresponde ao formato PDF. Envie o arquivo original.")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "PDF_COM_SENHA", "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca, "NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA", "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.")]
    public async Task Handle_DocumentoRecusado_ProjetaMotivoEMensagem(MotivoDeRecusaDoArquivo motivo, string codigo, string mensagem)
    {
        DocumentoAPublicar documento = Criar(StatusArquivoEnviado.EmVerificacao);
        documento.RegistrarRecusa(motivo);
        DocumentoAPublicarDto item = await Listar(documento);
        item.MotivoDaRecusa.Should().Be(codigo);
        item.Mensagem.Should().Be(mensagem);
    }

    private static DocumentoAPublicar Criar(StatusArquivoEnviado estado)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(Guid.NewGuid(), FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), TimeSpan.FromMinutes(15)).Value!;
        if (estado != StatusArquivoEnviado.Pendente) documento.EnviarParaVerificacao("etag");
        if (estado == StatusArquivoEnviado.Confirmado) documento.RegistrarVerificado(100, new string('a', 64), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), documento.ChaveDefinitivaPrevista);
        if (estado == StatusArquivoEnviado.Recusado) documento.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha);
        if (estado == StatusArquivoEnviado.ReenvioNecessario) documento.RegistrarReenvioNecessario();
        return documento;
    }

    private static async Task<DocumentoAPublicarDto> Listar(DocumentoAPublicar documento)
    {
        IUnidadeDonaDoProcesso donos = Substitute.For<IUnidadeDonaDoProcesso>();
        IDocumentoAPublicarRepository documentos = Substitute.For<IDocumentoAPublicarRepository>();
        donos.DoProcessoAsync(documento.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        documentos.ListarPorProcessoAsync(documento.ProcessoSeletivoId, Arg.Any<FinalidadeDoDocumento?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns([documento]);
        Result<ListarDocumentosAPublicarResult> resultado = await ListarDocumentosAPublicarQueryHandler.Handle(
            new(documento.ProcessoSeletivoId, Finalidade: null, FaseId: null),
            new AlcanceDosDocumentosAPublicar(donos, Substitute.For<IUnidadeDaFaseNaVersaoVigente>(),
                new AcessoAPublicacaoDaFase(Substitute.For<IVerificadorDeAcesso>(), Substitute.For<IUnidadeDaFaseNaVersaoVigente>()), Substitute.For<IVerificadorDeAcesso>()), documentos, CancellationToken.None);
        return resultado.Value!.Items.Single();
    }
}
