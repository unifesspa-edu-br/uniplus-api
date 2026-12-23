namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A pessoa que atua no julgamento, com a banca e o prazo de recurso como estão naquele instante.</summary>
/// <param name="Pessoa">Quem propõe, vota, encerra a votação, devolve a proposta ou decide.</param>
/// <param name="Lugares">Os lugares da banca no instante.</param>
/// <param name="Regra">A regra de deliberação da versão que rege o julgamento.</param>
/// <param name="FimDoPrazo">O instante em que o prazo de recurso termina; a partir dele a banca julga.</param>
/// <param name="Impedida">Se a pessoa ou a banca está impedida de julgar este recurso.</param>
/// <param name="Instante">O instante do ato.</param>
public sealed record AtuacaoNoJulgamento(PessoaDaBanca Pessoa, LugaresDaBanca Lugares, RegraDeDeliberacao Regra,
    DateTimeOffset FimDoPrazo, bool Impedida, DateTimeOffset Instante)
{
    internal LugarDeVoto? Lugar => Lugares.DaPessoa(Pessoa);

    internal int Integrantes => Regra.Integrantes!.Value;

    internal IEnumerable<FieldError> RecusasDoImpedimentoEDoPrazo()
    {
        if (Impedida) { yield return new(null, JulgamentoDeRecursoErrors.ImpedidoDeJulgar()); }
        if (Instante < FimDoPrazo) { yield return new(null, JulgamentoDeRecursoErrors.PrazoEmCurso()); }
    }

    internal IEnumerable<FieldError> RecusasDaBancaIncompleta()
    {
        int faltam = Lugares.TitularesQueFaltam(Integrantes);
        if (faltam > 0) { yield return new(null, JulgamentoDeRecursoErrors.DesignacaoIncompleta(faltam)); }
    }

    /// <summary>
    /// Quantos votos a votação espera: o quórum ou, no encerramento por todos os titulares, os lugares que já votaram, os que
    /// ainda podem votar e os que estão sem titular designado.
    /// </summary>
    internal int VotosEsperados(IEnumerable<Guid> lugaresQueVotaram)
    {
        int quorum = Regra.Quorum!.Value;
        return Regra.Encerramento == EncerramentoDaVotacao.TodosOsTitulares
            ? Math.Min(quorum, lugaresQueVotaram.Union(Lugares.QuePodemVotar).Count() + Lugares.TitularesQueFaltam(Integrantes))
            : quorum;
    }
}
