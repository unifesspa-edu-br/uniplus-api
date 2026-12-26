namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O formulário do recurso, na versão do edital que rege o prazo. O prazo que vale é o do recurso, não o do formulário.</summary>
public sealed record FormularioDoRecursoDto(
    PrazoDeRecursoAbertoDto Prazo,
    FormularioApresentadoDoProcessoDto Formulario,
    [property: Description("Os documentos que a pessoa pode enviar neste recurso.")] IReadOnlyList<DocumentoAceitoNoRecursoDto> DocumentosAceitos,
    [property: Description("Os documentos que a pessoa já enviou neste prazo, antes ou depois de apresentar o recurso.")] IReadOnlyList<DocumentoDoRecursoDto> Documentos);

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
