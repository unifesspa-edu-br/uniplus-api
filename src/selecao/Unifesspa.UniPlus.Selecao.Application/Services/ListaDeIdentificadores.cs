namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Um identificador da lista de um pedido e a posição em que aparece pela primeira vez.</summary>
internal sealed record IdentificadorDoPedido(string Campo, Guid Id, int Posicao)
{
    internal FieldError Recusado(DomainError erro) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{Campo}[{Posicao}]"), erro);
}

/// <summary>Os erros que cada pedido dá à lista vazia, à que passa do máximo e ao identificador repetido.</summary>
internal sealed record ErrosDaLista(DomainError Vazia, DomainError AcimaDoMaximo, DomainError Repetido);

/// <summary>
/// A lista de identificadores de um pedido: cada um uma vez, na ordem do pedido, e as recusas que a lista tem por si, sem consultar o banco.
/// </summary>
internal sealed record ListaDeIdentificadores(IReadOnlyList<IdentificadorDoPedido> Distintos, IReadOnlyList<FieldError> Recusas)
{
    internal bool PassaDoMaximo { get; private init; }

    internal static ListaDeIdentificadores De(string campo, IReadOnlyList<Guid>? informados, int maximo, ErrosDaLista erros)
    {
        IdentificadorDoPedido[] todos = [.. (informados ?? []).Select((id, posicao) => new IdentificadorDoPedido(campo, id, posicao))];
        IdentificadorDoPedido[] distintos = [.. todos.DistinctBy(static identificador => identificador.Id)];
        return new(distintos, [.. DaQuantidade(campo, todos.Length, maximo, erros),
            .. todos.Except(distintos).Select(repetido => repetido.Recusado(erros.Repetido))])
        {
            PassaDoMaximo = todos.Length > maximo,
        };
    }

    private static IEnumerable<FieldError> DaQuantidade(string campo, int quantidade, int maximo, ErrosDaLista erros)
    {
        if (quantidade == 0) yield return new(campo, erros.Vazia);
        if (quantidade > maximo) yield return new(campo, erros.AcimaDoMaximo);
    }
}
