namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.FilasDeAcesso;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Obtém os totais visíveis das três filas de acesso, sem registrar leitura dos itens contados.</summary>
public sealed record ObterTotaisDasFilasDeAcessoQuery : IQuery<Result<TotaisDasFilasDeAcessoDto>>;

/// <summary>Totais das filas; nulo significa que a pessoa não tem acesso à respectiva fila.</summary>
/// <param name="Providencias">Quantidade de providências efetivamente abertas; nulo sem acesso.</param>
/// <param name="GestaoDeAcessos">Quantidade aguardando o gestor de acessos; nulo sem acesso.</param>
/// <param name="RepresentanteDoControlador">Quantidade aguardando proteção de dados; nulo sem acesso.</param>
public sealed record TotaisDasFilasDeAcessoDto(long? Providencias, long? GestaoDeAcessos, long? RepresentanteDoControlador);
