namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>O CPF completo da pessoa cuja conta se procura; só esta operação o recebe no corpo.</summary>
/// <param name="Cpf">O CPF, com ou sem pontuação.</param>
public sealed record PedidoDeConsultaDeConta(string? Cpf)
{
    /// <summary>Não imprime o CPF: o texto do objeto pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(PedidoDeConsultaDeConta);
}
