namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Consulta a situação da manifestação de interesse do dono do token no processo.</summary>
public sealed record ObterManifestacaoDoCandidatoQuery(Guid ProcessoSeletivoId) : IQuery<Result<ManifestacaoDeInteresseDoCandidatoDto>>;
