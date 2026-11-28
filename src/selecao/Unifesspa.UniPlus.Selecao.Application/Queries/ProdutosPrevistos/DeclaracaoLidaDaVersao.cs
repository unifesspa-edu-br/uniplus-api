namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens que a retificação que criou a versão declarou com novo resultado, ainda sem a ordem do ato dela.</summary>
internal sealed record DeclaracaoLidaDaVersao(int NumeroDaVersao, Guid AtoCriadorId, IReadOnlyList<IdentidadeDoItemDoEdital> Itens);
