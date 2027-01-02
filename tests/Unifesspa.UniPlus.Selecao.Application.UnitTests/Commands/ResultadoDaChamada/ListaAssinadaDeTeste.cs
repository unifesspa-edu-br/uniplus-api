namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A lista de uma chamada já gerada, com o PDF e a planilha dela e o assinado confirmado do PDF.</summary>
internal sealed record ListaAssinadaDeTeste(
    DocumentoDoResultado Documento, DocumentoAPublicar Pdf, DocumentoAPublicar Planilha, DocumentoAPublicar Assinado)
{
    private const string Conta = "conta-de-quem-assina";

    internal ArquivoAssinadoDoAto Par => new(
        Documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Id, Assinado.Id);

    /// <summary>A conferência da lista como em produção, com a origem dos dados no lugar da leitura do banco.</summary>
    internal static ConferenciaDaListaDaChamada Conferencia(
        IDocumentosDoResultadoRepository documentos, IDocumentoAPublicarRepository arquivos, OrigemDeTeste origem) => new(
        documentos,
        new ConferenciaDoDocumentoNaPublicacao(new(Substitute.For<ILeituraNoMesmoInstante>(), new OrigensDoDocumento(origem, origem)), arquivos),
        new ConferenciaDosArquivosDoResultado(arquivos));

    internal static ListaAssinadaDeTeste Criar(
        OcorrenciaDoItemDoEdital item, ChamadaDeOrigem origem, Guid versaoId, string resumo, string assinante, DateTimeOffset agora)
    {
        AssinantesDaEmissao assinantes = AssinantesDaEmissao.Criar([new AssinanteApto(1, Conta, assinante)]);
        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(item, origem, versaoId,
            ResumoDoDocumento.ComAssinantes(resumo, assinantes.Aptos), new(Conta, assinante, agora), agora.AddHours(1), assinantes);
        DocumentoAPublicar pdf = Gerado(item.ProcessoSeletivoId, "lista.pdf", FormatoDeDocumento.Pdf, agora);
        DocumentoAPublicar planilha = Gerado(item.ProcessoSeletivoId, "lista.ods", FormatoDeDocumento.Ods, agora);
        Guid[] inscricoes = [Guid.CreateVersion7()];
        documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, inscricoes),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, planilha, inscricoes)], agora).Should().BeTrue();
        return new(documento, pdf, planilha, Assinar(pdf, agora));
    }

    /// <summary>O PDF assinado do arquivo gerado, já conferido.</summary>
    internal static DocumentoAPublicar Assinar(DocumentoAPublicar gerado, DateTimeOffset agora)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, new RelogioFixo(agora), TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag-ficticia").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, gerado.HashSha256!, agora, assinado.ChaveDefinitivaPrevista, comparadoComOGerado: true)
            .Should().BeTrue();
        return assinado;
    }

    private static DocumentoAPublicar Gerado(Guid processoId, string nome, FormatoDeDocumento formato, DateTimeOffset agora)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(processoId, nome, formato, agora.AddHours(1));
        arquivo.RegistrarGerado(100, new string('d', 64), agora);
        return arquivo;
    }
}
