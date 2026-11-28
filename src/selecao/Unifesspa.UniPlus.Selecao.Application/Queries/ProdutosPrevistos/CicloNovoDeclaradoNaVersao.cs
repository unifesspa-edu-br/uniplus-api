namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A declaração, feita por uma retificação publicada, de que o item precisa de um novo resultado.
/// </summary>
/// <param name="Item">A identidade do item que a retificação declarou.</param>
/// <param name="OrdemDeRegistroDoAtoDaRetificacao">
/// A ordem de registro do ato da retificação que criou a versão com a declaração: é ela, e não o instante, que diz
/// se a declaração veio antes ou depois da publicação do item.
/// </param>
internal sealed record CicloNovoDeclaradoNaVersao(IdentidadeDoItemDoEdital Item, long OrdemDeRegistroDoAtoDaRetificacao);
