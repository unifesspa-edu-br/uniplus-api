namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>A pessoa que atua no julgamento, com a banca e o prazo de recurso como estão naquele instante.</summary>
/// <param name="NaVotacao">Quem propõe, vota, encerra a votação, devolve a proposta ou decide, com os lugares da banca, a regra que rege o julgamento e o instante do ato.</param>
/// <param name="FimDoPrazo">O instante em que o prazo de recurso termina; a partir dele a banca julga.</param>
public sealed record AtuacaoNoJulgamento(AtuacaoNaVotacao NaVotacao, DateTimeOffset FimDoPrazo)
{
    /// <summary>Se a regra que rege o julgamento entrega a decisão a uma só pessoa, sem voto nem votação.</summary>
    public bool UmaSoPessoaDecide => NaVotacao.Regra.AtoIndividualSemVotacao;

    internal IEnumerable<FieldError> RecusasDoPrazo()
    {
        if (NaVotacao.Instante < FimDoPrazo) { yield return new(null, JulgamentoDeRecursoErrors.PrazoEmCurso()); }
    }
}
