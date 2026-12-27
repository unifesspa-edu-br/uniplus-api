namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>Consulta a declaração publicada para a equipe da fase.</summary>
public sealed record ObterManifestacaoDeInteresseDaFaseQuery(Guid ProcessoSeletivoId, Guid FaseId)
    : IQuery<Result<ManifestacaoDeInteresseDaFaseDto>>;
