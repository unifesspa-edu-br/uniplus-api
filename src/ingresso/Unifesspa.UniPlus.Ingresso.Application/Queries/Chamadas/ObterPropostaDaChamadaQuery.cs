namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os totais da lista que uma chamada ainda não publicada teria.</summary>
public sealed record ObterPropostaDaChamadaQuery(Guid ProcessoSeletivoId, Guid FaseId, int Numero)
    : IQuery<Result<PropostaDaChamadaDto>>;
