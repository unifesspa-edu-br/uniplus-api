namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// Passo 1 do envio de um documento do recurso: cria o arquivo pendente e devolve a URL pré-assinada de PUT. O campo ausente é recusado
/// junto das demais recusas.
/// </summary>
/// <param name="ProcessoSeletivoId">O processo seletivo da inscrição.</param>
/// <param name="PrazoId">O prazo de recurso, que identifica o recurso da pessoa.</param>
/// <param name="ExigenciaId">A exigência: do formulário do recurso ou de um documento que o parecer publicado não aceitou.</param>
/// <param name="TipoDeMidia"><c>application/pdf</c>, <c>image/jpeg</c> ou <c>image/png</c>.</param>
/// <param name="TamanhoBytes">O tamanho que o cliente vai enviar.</param>
/// <param name="OcorrenciaId">A pessoa da família do documento não aceito; nula quando ele é da própria pessoa candidata.</param>
public sealed record IniciarEnvioDeDocumentoDoRecursoCommand(
    Guid ProcessoSeletivoId, Guid PrazoId, Guid? ExigenciaId, string? TipoDeMidia, long? TamanhoBytes, string? OcorrenciaId = null)
    : ICommand<Result<IniciarEnvioDeDocumentoDaInscricaoDto>>;
