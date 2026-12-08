namespace Unifesspa.UniPlus.Regras.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

internal sealed class CondicoesLidasDoPredicado
{
    private readonly List<CondicaoNaPosicao> _condicoes = [];
    private readonly List<FieldError> _recusas = [];

    internal void RecusarClausula(int clausula, DomainError recusa) =>
        _recusas.Add(new FieldError($"[{clausula}]", recusa));

    internal void AcrescentarCondicao(int clausula, int posicao, Result<CondicaoDnf> lida)
    {
        _recusas.AddRange(lida.Errors.Select(erro => erro.NoCaminhoDe($"[{clausula}][{posicao}]")));
        if (lida.IsSuccess)
        {
            _condicoes.Add(new CondicaoNaPosicao(clausula, posicao, lida.Value!));
        }
    }

    internal PredicadoLido Leitura(bool enviada)
    {
        PredicadoDnf? predicado = enviada ? PredicadoDnf.DasCondicoesAceitas(_condicoes) : null;
        return new PredicadoLido(_recusas.Count == 0 ? predicado : null, predicado, _recusas.AsReadOnly());
    }

    internal Result<PredicadoDnf> Predicado() => _recusas.Count > 0
        ? Result<PredicadoDnf>.ValidationFailure(_recusas)
        : Result<PredicadoDnf>.Success(PredicadoDnf.DasCondicoesAceitas(_condicoes));
}
