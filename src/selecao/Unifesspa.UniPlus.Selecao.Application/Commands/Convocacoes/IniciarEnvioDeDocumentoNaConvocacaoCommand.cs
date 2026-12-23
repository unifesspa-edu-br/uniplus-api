namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Inicia o envio de um documento exigido num formulário de uma convocação do dono do token. Os campos do arquivo são os do
/// envio na inscrição.
/// </summary>
public sealed record IniciarEnvioDeDocumentoNaConvocacaoCommand(
    Guid ProcessoSeletivoId,
    FormularioPedido Formulario,
    Guid? ExigenciaId,
    string? OcorrenciaId,
    Guid? ApresentacaoId,
    string? TipoDeMidia,
    long? TamanhoBytes) : ICommand<Result<IniciarEnvioDeDocumentoDaInscricaoDto>>;
