namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>Consulta o prazo atual da manifestação de interesse de uma chamada, na fase que faz as chamadas.</summary>
public sealed record ObterPrazoDaManifestacaoQuery(Guid ProcessoSeletivoId, Guid FaseId, int NumeroDaChamada)
    : IQuery<Result<PrazoDaManifestacaoDto>>;
