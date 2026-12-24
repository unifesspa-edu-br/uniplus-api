namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

/// <summary>As sessões da própria pessoa, pela inscrição ativa dela no processo.</summary>
public sealed record ListarSessoesDaInscricaoQuery(Guid ProcessoSeletivoId) : IQuery<Result<IReadOnlyList<SessaoDaInscricaoDto>>>;
