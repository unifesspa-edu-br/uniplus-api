namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using DTOs;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// Confirma, com o ETag que o PUT devolveu, o envio de um arquivo de um formulário de uma convocação do dono do token; a API
/// põe o arquivo em verificação.
/// </summary>
public sealed record ConfirmarEnvioDeDocumentoNaConvocacaoCommand(
    Guid ProcessoSeletivoId, FormularioPedido Formulario, Guid ArquivoId, string ETag) : ICommand<Result<ArquivoDaApresentacaoDto>>;
