namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As convocações da inscrição do dono do token no processo seletivo (`GET .../inscricao/convocacoes`).</summary>
public sealed record ListarConvocacoesDaInscricaoQuery(Guid ProcessoSeletivoId) : IQuery<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>>;
