namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using System.Text.Json;

using Commands.ProcessosSeletivos;

using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record AnalisarRetificacaoQuery(
    Guid ProcessoId, PrecondicaoIfMatch Precondicao, JsonElement Configuracao,
    IReadOnlyList<CicloNovoNoPedido?>? CiclosNovos, DateTimeOffset? PeriodoInscricaoInicio,
    DateTimeOffset? PeriodoInscricaoFim, string? TipoAtoCodigo) : IQuery<Result<AnaliseDaRetificacaoDto>>;
