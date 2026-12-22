namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Um formulário de uma convocação do dono do token, com o que ele já guardou.</summary>
public sealed record ObterFormularioDaConvocacaoQuery(Guid ProcessoSeletivoId, Guid ConvocacaoId, string FormularioCodigo)
    : IQuery<Result<FormularioDaConvocacaoDto>>;
