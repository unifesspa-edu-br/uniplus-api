namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDoPreenchimentoDasVagas
{
    internal static DomainError PreenchimentoNaoDeclarado() => new(
        PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado,
        "Declare o preenchimento das vagas: a ordem de ocupação e o quadro de remanejamento.");

    internal static DomainError RegraDoMomentoNaoDeclarada() => new(
        PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria,
        "Escolha no catálogo a regra que indica quando as vagas sem candidato serão remanejadas.");

    public static Result<PreenchimentoDasVagas> Planejar(
        IReadOnlyCollection<ConfiguracaoDistribuicaoVagas> ofertas, PreenchimentoDeclarado declarado)
    {
        ArgumentNullException.ThrowIfNull(ofertas);
        ArgumentNullException.ThrowIfNull(declarado);
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        IReadOnlyList<FieldError> recusas = [.. ConferirSemAsOfertas(declarado, forma),
            .. ConferirCoerencia(forma.Itens, ofertas.ToList(), declarado.Ocupacao?.Encontrada, declarado.Quadro?.Encontrada)];
        return recusas.Count > 0 ? Result<PreenchimentoDasVagas>.ValidationFailure(recusas) : Montar(declarado, forma.Itens);
    }

    internal static IReadOnlyList<FieldError> ConferirCoerencia(ItensAceitosDoPreenchimento itens,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, RegraDoCatalogoCitada? ocupacao, RegraDoCatalogoCitada? quadro)
    {
        bool temOfertaAberta = ofertas.Any(o => PoliticaDaDistribuicaoDeVagas.RolFechado(o.RegraDistribuicao.Codigo) is null);
        bool quadroAberto = quadro?.Tipo == TipoRegra.RegraQuadroRemanejamento
            && DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(quadro.DeclaracaoDaRegra) is null;
        return [.. ConferenciaDoPreenchimentoComAsRegras.ConferirConjuntoAberto(ocupacao, quadro, temOfertaAberta),
            .. CoerenciaDoPreenchimentoComAsOfertas.Conferir(itens, ofertas, quadroAberto)];
    }

    public static IReadOnlyList<FieldError> ConferirSemAsOfertas(PreenchimentoDeclarado declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);
        return ConferirSemAsOfertas(declarado, PreenchimentoDasVagas.ConferirForma(declarado));
    }

    private static IReadOnlyList<FieldError> ConferirSemAsOfertas(PreenchimentoDeclarado declarado, FormaDoPreenchimento forma) =>
        [.. forma.Recusas, .. ConferenciaDoPreenchimentoComAsRegras.ConferirSemAsOfertas(declarado, forma.Itens)];

    private static Result<PreenchimentoDasVagas> Montar(PreenchimentoDeclarado declarado, ItensAceitosDoPreenchimento itens) =>
        Result<PreenchimentoDasVagas>.Success(PreenchimentoDasVagas.Criar(
            declarado.Ocupacao!.Encontrada!.Referencia, declarado.Quadro!.Encontrada!.Referencia,
            declarado.Momento?.Encontrada?.Referencia, itens));
}
