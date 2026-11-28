namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Os itens que quem envia escolheu para a solicitação, cada um com a posição na lista, conferidos na forma antes de
/// qualquer leitura (ADR-0125). O item repetido conta uma vez. A forma que falta em um item não impede a busca dos
/// outros nem a conferência da permissão dos cadastros pedidos, que vem antes (ADR-0078).
/// </summary>
/// <param name="Itens">A posição e o item de cada item completo, o que se busca entre os pendentes.</param>
/// <param name="Cadastros">Os cadastros de todos os itens com cadastro válido, inclusive os que faltam o identificador.</param>
/// <param name="Recusas">A recusa de forma de cada item: nulo, cadastro fora do vocabulário, identificador ausente ou vazio.</param>
internal sealed record PedidoDeSolicitacao(
    IReadOnlyList<(int Indice, ItemDaProtecao Item)> Itens,
    IReadOnlySet<CadastroDoCatalogo> Cadastros,
    IReadOnlyList<FieldError> Recusas)
{
    /// <summary>Os identificadores pedidos do cadastro, sem repetição.</summary>
    public HashSet<Guid> IdsDe(CadastroDoCatalogo cadastro) =>
        [.. Itens.Where(i => i.Item.Cadastro == cadastro).Select(static i => i.Item.ItemId)];

    /// <summary>
    /// Todas as recusas do pedido depois da leitura: a forma de cada item e a de cada item completo que não veio entre os
    /// pendentes lidos, na posição em que foi pedido.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasAposALeitura(IReadOnlySet<Guid> tiposLidos, IReadOnlySet<Guid> fatosLidos) =>
    [
        .. Recusas,
        .. Itens
            .Where(i => !(i.Item.Cadastro == CadastroDoCatalogo.TipoDocumento ? tiposLidos : fatosLidos).Contains(i.Item.ItemId))
            .Select(static i => ItemNaoPendente(i.Indice)),
    ];

    /// <summary>O pedido lido: os itens completos, os cadastros pedidos e a recusa de cada item que falta alguma parte.</summary>
    public static PedidoDeSolicitacao Ler(IReadOnlyList<ItemParaSolicitarDto?> itens)
    {
        ArgumentNullException.ThrowIfNull(itens);

        (int Indice, ItemParaSolicitarDto? Item, CadastroDoCatalogo? Cadastro)[] lidos =
            [.. itens.Select(static (item, indice) => (indice, item, CadastroDe(item)))];

        return new PedidoDeSolicitacao(
            [.. lidos.Where(static l => l.Cadastro is not null && l.Item!.Id is { } id && id != Guid.Empty)
                .Select(static l => (l.Indice, new ItemDaProtecao(l.Cadastro!.Value, l.Item!.Id!.Value)))],
            lidos.Where(static l => l.Cadastro is not null).Select(static l => l.Cadastro!.Value).ToHashSet(),
            [.. lidos.SelectMany(static l => RecusasDoItem(l.Item, l.Indice))]);
    }

    private static CadastroDoCatalogo? CadastroDe(ItemParaSolicitarDto? item) =>
        item is not null && CadastrosDoCatalogo.TryAnalisar(item.Cadastro, out CadastroDoCatalogo cadastro) ? cadastro : null;

    private static IEnumerable<FieldError> RecusasDoItem(ItemParaSolicitarDto? item, int indice)
    {
        if (item is null)
        {
            return [new($"itens[{indice}]", new DomainError(
                ProtecaoDoCatalogoErrorCodes.CadastroInvalido, "O item deve informar o cadastro e o identificador."))];
        }

        return CadastrosDoCatalogo.TryAnalisar(item.Cadastro, out _)
            ? RecusaDoIdentificador(item.Id, indice)
            : [new FieldError($"itens[{indice}].cadastro", new DomainError(
                ProtecaoDoCatalogoErrorCodes.CadastroInvalido,
                $"O cadastro do item deve ser {string.Join(" ou ", CadastrosDoCatalogo.TokensCanonicos)}.")), .. RecusaDoIdentificador(item.Id, indice)];
    }

    // O identificador omitido é recusado como obrigatório; o informado vazio segue como item não pendente.
    private static IEnumerable<FieldError> RecusaDoIdentificador(Guid? id, int indice) => id switch
    {
        null => [new FieldError($"itens[{indice}].id", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o identificador do item."))],
        { } vazio when vazio == Guid.Empty => [ItemNaoPendente(indice)],
        _ => [],
    };

    private static FieldError ItemNaoPendente(int indice) => new($"itens[{indice}].id", new DomainError(
        ProtecaoDoCatalogoErrorCodes.ItemNaoPendente,
        "O item não existe ou não está pendente de solicitação; atualize a lista e selecione de novo."));
}
