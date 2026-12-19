namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class FaseComTiposDeDecisaoBuilder
{
    internal static FaseCronograma Reconstituir(FaseCronograma fase, IReadOnlyList<string?> tipos, RegraRecursoFase? regra = null) =>
        FaseCronograma.Reidratar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!, fase.Id, Origem(fase), Cronograma(fase),
            new PublicacoesDaFase([.. fase.Produtos], regra ?? fase.RegraRecurso, tipos, fase.RegraDeHomologacao),
            [.. fase.BancasRequeridas]);

    private static OrigemDoTipoDeFase Origem(FaseCronograma fase) =>
        OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
            fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao).ComNome(fase.TipoFaseNome);

    private static DecisoesDeCronogramaDaFase Cronograma(FaseCronograma fase) =>
        new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel)
        { NoMesmoMomentoDaAnterior = fase.NoMesmoMomentoDaAnterior };
}
