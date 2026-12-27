namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O formulário do recurso, na versão do edital que rege o prazo. O prazo que vale é o do recurso, não o do formulário.</summary>
public sealed record FormularioDoRecursoDto(
    PrazoDeRecursoAbertoDto Prazo,
    FormularioApresentadoDoProcessoDto Formulario,
    [property: Description("Os documentos que a pessoa pode enviar neste recurso.")] IReadOnlyList<DocumentoAceitoNoRecursoDto> DocumentosAceitos,
    [property: Description("Os arquivos que a pessoa já enviou neste prazo, antes ou depois de apresentar o recurso, para os documentos do formulário.")] IReadOnlyList<DocumentoDoRecursoDto> Documentos,
    [property: Description("Os documentos que o parecer publicado não aceitou. No recurso contra a análise documental, cada um é anexado de novo, ainda que seja o mesmo arquivo.")] IReadOnlyList<DocumentoNaoAceitoNoRecursoDto> DocumentosNaoAceitos);

/// <summary>Um documento que o parecer publicado não aceitou, sem quem decidiu nem os votos.</summary>
public sealed record DocumentoNaoAceitoNoRecursoDto(
    [property: Description("A decisão a que o documento pertence.")] CodigoComRotulo<TipoMotivoDeDecisao> Decisao,
    [property: Description("O que o envio do documento informa em exigenciaId.")] Guid ExigenciaId,
    [property: Description("O que o envio do documento informa em ocorrenciaId, como recebido; nulo quando o documento não é pedido por pessoa da família.")] string? OcorrenciaId,
    [property: Description("O nome do documento.")] string NomeDoDocumento,
    [property: Description("A pessoa da família, como consta no comprovante da convocação, inclusive a própria pessoa candidata quando ela integra a composição; nulo quando o documento não é pedido por pessoa da família.")] string? PessoaDaFamilia,
    [property: Description("Por que o documento não foi aceito; nulo quando o parecer não indica motivo.")] MotivoDoParecerNoResultadoDto? Motivo,
    [property: Description("O texto do parecer sobre o documento; nulo quando não há.")] string? Texto,
    [property: Description("Os itens do edital que o documento descumpre.")] IReadOnlyList<string> ItensDoEdital,
    IReadOnlyList<CodigoComRotulo<FormatoPermitido>> FormatosAceitos,
    [property: Description("O menor limite entre os formatos aceitos; o envio confere o do formato escolhido.")] long TamanhoMaximoBytes,
    [property: Description("Os arquivos que a pessoa já enviou neste prazo para este documento.")] IReadOnlyList<DocumentoDoRecursoDto> Arquivos);

/// <summary>Um documento que o formulário do recurso aceita.</summary>
public sealed record DocumentoAceitoNoRecursoDto(
    [property: Description("O que o envio do documento informa em exigenciaId.")] Guid ExigenciaId,
    string Nome,
    [property: Description("Se o edital pede o documento. A falta dele não impede a apresentação do recurso.")] bool Obrigatorio,
    IReadOnlyList<CodigoComRotulo<FormatoPermitido>> FormatosAceitos,
    [property: Description("O menor limite entre os formatos aceitos; o envio confere o do formato escolhido.")] long TamanhoMaximoBytes)
{
    internal static DocumentoAceitoNoRecursoDto De(DocumentoExigido exigencia) => new(
        exigencia.Id, exigencia.TipoDocumentoNome, exigencia.Obrigatorio,
        [.. ArquivoDaApresentacao.FormatosAceitosPor(exigencia).Select(CodigoComRotulo<FormatoPermitido>.De)],
        ArquivoDaApresentacao.LimiteAnunciadoDe(exigencia));
}
