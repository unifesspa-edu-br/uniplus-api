namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os links que o pedido informa, como vieram; nulo é o que ele não envia, e que mantém o atual.</summary>
public sealed record LinksPedidos(string? Entrevista, string? Discussao)
{
    // A impressão padrão do registro não mostra os links.
    public override string ToString() => nameof(LinksPedidos);
}

/// <summary>Os links das salas em claro, só na memória; nulo quer dizer que não há o link.</summary>
public sealed record LinksAbertos(LinkDaSala? Entrevista, LinkDaSala? Discussao);

/// <summary>Por que cada link não pode ser informado; nulo quando pode.</summary>
public sealed record RecusasDosLinks(DomainError? Entrevista, DomainError? Discussao);
