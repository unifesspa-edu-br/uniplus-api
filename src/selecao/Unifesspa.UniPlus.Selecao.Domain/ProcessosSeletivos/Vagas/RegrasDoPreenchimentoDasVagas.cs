namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class RegrasDoPreenchimentoDasVagas
{
    public static Result<PreenchimentoDasVagas> Planejar(
        IReadOnlyCollection<ConfiguracaoDistribuicaoVagas> ofertas, PreenchimentoDeclarado declarado)
    {
        ArgumentNullException.ThrowIfNull(ofertas);
        ArgumentNullException.ThrowIfNull(declarado);
        FormaDoPreenchimento forma = PreenchimentoDasVagas.ConferirForma(declarado);
        RegraCatalogo? quadro = declarado.Quadro?.Encontrada;
        bool quadroAberto = quadro?.Tipo == TipoRegra.RegraQuadroRemanejamento
            && DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(quadro.DeclaracaoDaRegra) is null;
        IReadOnlyList<FieldError> recusas = [.. forma.Recusas,
            .. ConferenciaDoPreenchimentoComAsRegras.Conferir(declarado, forma.Itens, ofertas.Any(o => PoliticaDaDistribuicaoDeVagas.RolFechado(o.RegraDistribuicao.Codigo) is null)),
            .. CoerenciaDoPreenchimentoComAsOfertas.Conferir(forma.Itens, ofertas.ToList(), quadroAberto)];
        return recusas.Count > 0 ? Result<PreenchimentoDasVagas>.ValidationFailure(recusas) : Montar(declarado, forma.Itens);
    }

    private static Result<PreenchimentoDasVagas> Montar(PreenchimentoDeclarado declarado, ItensAceitosDoPreenchimento itens) =>
        Result<PreenchimentoDasVagas>.Success(PreenchimentoDasVagas.Criar(
            declarado.Ocupacao!.Encontrada!.Referencia(), declarado.Quadro!.Encontrada!.Referencia(),
            declarado.Momento?.Encontrada?.Referencia(), itens));
}
