namespace Unifesspa.UniPlus.Selecao.Application.Queries.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record ObterSituacaoDosPareceresQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca Ato) : IQuery<Result<IReadOnlyList<SituacaoDosPareceresDto>>>;
