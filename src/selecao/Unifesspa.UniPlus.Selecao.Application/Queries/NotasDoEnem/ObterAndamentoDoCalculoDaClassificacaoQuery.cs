namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <param name="AtoAutorizado">O ato da banca em que o acesso foi decidido.</param>
public sealed record ObterAndamentoDoCalculoDaClassificacaoQuery(Guid ProcessoSeletivoId, Guid EtapaProcessoId, AtoAutorizadoDaBanca AtoAutorizado)
    : IQuery<Result<AndamentoDoCalculoDaClassificacaoDto>>;
