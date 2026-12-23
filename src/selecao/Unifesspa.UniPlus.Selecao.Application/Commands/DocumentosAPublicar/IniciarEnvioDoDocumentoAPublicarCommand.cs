namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Domain.Enums;

using DTOs;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Passo 1 do envio de um documento que o processo vai publicar: cria o registro pendente com o
/// nome e o tipo de mídia e devolve a URL pré-assinada de PUT — o arquivo não trafega pela API.
/// </summary>
/// <param name="Finalidade">Código de <see cref="FinalidadeDoDocumento"/>: para que o documento é enviado; obrigatória e imutável. No envio para uma fase não é lida: o documento é sempre de ato.</param>
/// <param name="NomeArquivo">O nome com que a pessoa recebe o arquivo no download.</param>
/// <param name="TipoDeMidia"><c>application/pdf</c>, DOCX ou ODT.</param>
/// <param name="FaseId">A fase para cujos atos o arquivo é enviado; nula no envio pela unidade dona do processo.</param>
public sealed record IniciarEnvioDoDocumentoAPublicarCommand(
    Guid ProcessoSeletivoId, [property: AceitaCodigosDe<FinalidadeDoDocumento>] string? Finalidade, string? NomeArquivo, string? TipoDeMidia,
    Guid? FaseId) : ICommand<Result<IniciarEnvioDoDocumentoAPublicarDto>>;
