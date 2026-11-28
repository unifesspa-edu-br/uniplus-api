namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>
/// O painel de conformidade do rascunho, calculado sobre o documento dele pela mesma leitura, a mesma formação do processo e a mesma
/// conferência da publicação, sem gravar nada.
/// </summary>
/// <param name="Id">O identificador do rascunho.</param>
public sealed record ObterConformidadeDoRascunhoQuery(Guid Id)
    : IQuery<Result<RespostaComRevisaoDoRascunho<ConformidadeProcessoSeletivoDto>>>;
