namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Obtém os totais visíveis das três filas de acesso, sem registrar leitura dos itens contados.</summary>
public sealed record ObterTotaisDasFilasDeAcessoQuery : IQuery<Result<TotaisDasFilasDeAcessoDto>>;
