namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs.Comprovantes;

using Kernel.Results;

using Services.Convocacoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// O comprovante número <paramref name="Numero"/> de um formulário enviado por uma convocação do dono do token: o primeiro
/// envio é o comprovante 1 e cada reenvio emite o próximo.
/// </summary>
public sealed record ObterComprovanteDaConvocacaoQuery(Guid ProcessoSeletivoId, FormularioPedido Formulario, int Numero)
    : IQuery<Result<ComprovanteDaConvocacaoDto>>;
