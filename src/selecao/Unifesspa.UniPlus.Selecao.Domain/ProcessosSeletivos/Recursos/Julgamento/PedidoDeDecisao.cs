namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que se informa para decidir o recurso.
/// </summary>
/// <param name="PropostaId">A proposta sobre a qual se decide.</param>
/// <param name="MotivoId">O motivo no cadastro, entre os que o processo escolheu.</param>
/// <param name="Justificativa">O texto em claro.</param>
/// <param name="ItensDoEdital">Os itens do edital descumpridos, como foram digitados; nula ou vazia quando nenhum é citado.</param>
/// <param name="Sentido">O sentido informado para a decisão, quando necessário.</param>
public sealed record PedidoDeDecisao(Guid PropostaId, Guid? MotivoId, string? Justificativa, IReadOnlyList<string?>? ItensDoEdital = null,
    SentidoDoMotivo? Sentido = null)
{
    private const string CampoDosItens = "itensDoEdital";

    /// <summary>Os itens do edital como se gravam, ou as recusas deles.</summary>
    internal Result<ItensDoEditalDescumpridos> ConferirItens() => ItensDoEditalDescumpridos.Criar(ItensDoEdital, CampoDosItens);

    internal IReadOnlyList<FieldError> RecusasDosDados(SentidoDoMotivo? sentido) =>
        [.. RecusasDosItens(sentido), .. JustificativaDoJulgamento.Recusas(Justificativa)];

    /// <summary>As recusas de cada item e, no sentido favorável, a de que itens não são admitidos.</summary>
    /// <param name="sentido">O sentido da decisão; nulo enquanto ele não é conhecido.</param>
    internal IReadOnlyList<FieldError> RecusasDosItens(SentidoDoMotivo? sentido)
    {
        List<FieldError> recusas = [.. ConferirItens().Errors];
        if (sentido == SentidoDoMotivo.Favoravel && ItensDoEdital is { Count: > 0 })
        {
            recusas.Add(new(CampoDosItens, ParecerDaBancaErrors.ItensDoEditalNaoAdmitidos()));
        }

        return recusas;
    }

    // O motivo tem sentido, e a justificativa e os itens são dado sensível: nenhum deles aparece.
    public override string ToString() => $"{nameof(PedidoDeDecisao)} {{ PropostaId = {PropostaId} }}";
}
