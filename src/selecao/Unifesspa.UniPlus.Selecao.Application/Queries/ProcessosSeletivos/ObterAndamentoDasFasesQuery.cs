namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Consulta o andamento das fases da versão publicada vigente.</summary>
public sealed record ObterAndamentoDasFasesQuery(Guid ProcessoSeletivoId) : IQuery<Result<AndamentoFasesDto>>;
