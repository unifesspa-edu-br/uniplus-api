namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.DTOs;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed class CodigosDasPublicacoesPrevistasTests
{
    [Fact]
    public void SituacaoDoProdutoPrevisto_Valores_TemCodigoDeclarado() =>
        Enum.GetValues<SituacaoDoProdutoPrevisto>().Select(static valor => (valor, valor.Codigo()))
            .Should().Equal(
                (SituacaoDoProdutoPrevisto.Aberto, "ABERTO"),
                (SituacaoDoProdutoPrevisto.Publicado, "PUBLICADO"));

    [Fact]
    public void ImpedimentoDoProduto_Valores_TemCodigoDeclarado() =>
        Enum.GetValues<ImpedimentoDoProduto>().Select(static valor => (valor, valor.Codigo()))
            .Should().Equal(
                (ImpedimentoDoProduto.JaPublicado, "JA_PUBLICADO"),
                (ImpedimentoDoProduto.PreliminarNaoPublicado, "PRELIMINAR_NAO_PUBLICADO"),
                (ImpedimentoDoProduto.TipoDeAtoNaoVigente, "TIPO_DE_ATO_NAO_VIGENTE"),
                (ImpedimentoDoProduto.PrazoDeRecursoNaoRegistrado, "PRAZO_DE_RECURSO_NAO_REGISTRADO"),
                (ImpedimentoDoProduto.PrazoDeRecursoAberto, "PRAZO_DE_RECURSO_ABERTO"),
                (ImpedimentoDoProduto.RecursosSemJulgamento, "RECURSOS_SEM_JULGAMENTO"),
                (ImpedimentoDoProduto.ChamadaNaoIndicada, "CHAMADA_NAO_INDICADA"),
                (ImpedimentoDoProduto.PublicadoComAChamada, "PUBLICADO_COM_A_CHAMADA"));
}
