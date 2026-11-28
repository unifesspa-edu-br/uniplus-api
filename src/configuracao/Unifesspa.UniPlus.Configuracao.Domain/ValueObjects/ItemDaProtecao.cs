namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A identidade de um item sob o circuito de aprovação da proteção de dados: o cadastro (tipo de documento ou fato) e
/// o identificador do item nele. Liga ao item a manifestação e o ato, que não guardam chave estrangeira para ele.
/// </summary>
/// <param name="Cadastro">O cadastro do item.</param>
/// <param name="ItemId">O identificador do tipo de documento ou do fato.</param>
public readonly record struct ItemDaProtecao(CadastroDoCatalogo Cadastro, Guid ItemId)
{
    /// <summary>
    /// O item que o pedido aponta. O cadastro ausente ou fora do vocabulário (<c>TIPO_DOCUMENTO</c> ou <c>DADO_DO_CANDIDATO</c>,
    /// comparado sem os espaços das pontas) é recusado no campo <c>cadastro</c>, e o identificador ausente ou nulo, no
    /// campo <c>itemId</c>, junto das demais recusas do lote (ADR-0125); com qualquer recusa, devolve <see langword="null"/>.
    /// O identificador informado que não existe é recusado depois, como não encontrado.
    /// </summary>
    public static ItemDaProtecao? Ler(string? cadastro, Guid? itemId, List<FieldError> erros)
    {
        ArgumentNullException.ThrowIfNull(erros);

        bool cadastroLido = CadastrosDoCatalogo.TryAnalisar(cadastro, out CadastroDoCatalogo lido);
        erros.AddRange(RecusasDoItem(cadastroLido, itemId));

        return cadastroLido && itemId is { } id ? new ItemDaProtecao(lido, id) : null;
    }

    private static IEnumerable<FieldError> RecusasDoItem(bool cadastroLido, Guid? itemId)
    {
        if (!cadastroLido)
        {
            yield return new("cadastro", new DomainError(
                ProtecaoDoCatalogoErrorCodes.CadastroInvalido,
                $"O cadastro do item deve ser {string.Join(" ou ", CadastrosDoCatalogo.TokensCanonicos)}."));
        }

        if (itemId is null)
        {
            yield return new("itemId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o identificador do item."));
        }
    }
}
