namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>De que depende a banca começar a julgar: o fim do prazo de recurso e o reexame dos documentos reenviados.</summary>
/// <param name="FimDoPrazo">O instante em que o prazo de recurso termina.</param>
/// <param name="DocumentosPorConcluir">Quantos documentos reenviados nos recursos do julgamento ainda esperam o reexame.</param>
public sealed record InicioDoJulgamento(DateTimeOffset FimDoPrazo, int DocumentosPorConcluir)
{
    // Com o prazo aberto o reexame não começou, e só a recusa do prazo se informa.
    internal IEnumerable<FieldError> Recusas(DateTimeOffset instante)
    {
        if (instante < FimDoPrazo) { yield return new(null, JulgamentoDeRecursoErrors.PrazoEmCurso()); }
        else if (DocumentosPorConcluir > 0) { yield return new(null, JulgamentoDeRecursoErrors.ReexamePendente()); }
    }
}
