namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinitivoDaClassificacaoNosProcessosPublicadosTests
{
    [Theory(DisplayName = "O edital publicado declara um só resultado definitivo da classificação, na fase de resultado final")]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Definitivos_EditalPublicado_UmSoNaFaseDeResultadoFinal(string processo)
    {
        ConfiguracaoPublicada edital = EditalPublicadoDeTeste.Configuracao(processo);
        FaseCronograma resultadoFinal = edital.Cronograma.CronogramaFases.Single(static fase => fase.Codigo == "RESULTADO_FINAL");
        ProdutoDaFase definitivo = resultadoFinal.Produtos.Single(static produto => produto.Papel == PapelDaPublicacaoPrevista.Definitivo);

        ProjecaoDosProdutosPrevistos.DefinitivosDaClassificacao(edital)
            .Should().Equal(IdentidadeDoItemDoEdital.DaFase(resultadoFinal, definitivo));
    }
}
