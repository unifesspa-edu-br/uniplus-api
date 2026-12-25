namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O corpo do pedido de atribuição e as recusas que ele tem por si, sem consultar o banco. A lista acima do máximo não é consultada:
/// <see cref="Cadastros"/> fica vazia.
/// </summary>
internal sealed record PedidoDeAtribuicao(IReadOnlyList<IdentificadorDoPedido> Cadastros, TextoSensivel? Justificativa, IReadOnlyList<FieldError> Recusas)
{
    internal const int MaximoDeCadastros = 100;

    private static readonly ErrosDaLista ErrosDosCadastros = new(AvaliacaoDaConvocacaoErrors.NenhumaInformada(),
        AvaliacaoDaConvocacaoErrors.QuantidadeAcimaDoLimite(MaximoDeCadastros), AvaliacaoDaConvocacaoErrors.Repetida());

    internal IReadOnlyList<Guid> AvaliacaoIds => [.. Cadastros.Select(static cadastro => cadastro.Id)];

    internal static PedidoDeAtribuicao De(AtribuirCadastrosCommand command)
    {
        ListaDeIdentificadores cadastros = ListaDeIdentificadores.De("avaliacaoIds", command.AvaliacaoIds, MaximoDeCadastros, ErrosDosCadastros);
        Result<TextoSensivel> justificativa = JustificativaDeQuemConduz.Conferir(command.Justificativa);
        return new(cadastros.PassaDoMaximo ? [] : cadastros.Distintos, justificativa.Value,
            [.. cadastros.Recusas, .. RecusasDosDemaisCampos(command.DesignacaoId, justificativa)]);
    }

    private static IEnumerable<FieldError> RecusasDosDemaisCampos(Guid? designacaoId, Result<TextoSensivel> justificativa)
    {
        if (designacaoId is null) yield return new("designacaoId", new DomainError(CodigosDeValidacao.Obrigatorio, "Informe a pessoa que vai receber os cadastros."));
        if (justificativa.IsFailure) yield return new("justificativa", justificativa.Error!);
    }
}
