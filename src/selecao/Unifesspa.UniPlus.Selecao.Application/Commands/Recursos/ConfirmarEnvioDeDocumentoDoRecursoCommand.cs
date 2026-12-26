namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Passo 3 do envio: a pessoa confirma o PUT com o ETag que ele devolveu, e o arquivo entra em verificação.</summary>
public sealed record ConfirmarEnvioDeDocumentoDoRecursoCommand(Guid ProcessoSeletivoId, Guid PrazoId, Guid ArquivoId, string ETag)
    : ICommand<Result<ArquivoDaApresentacaoDto>>;
