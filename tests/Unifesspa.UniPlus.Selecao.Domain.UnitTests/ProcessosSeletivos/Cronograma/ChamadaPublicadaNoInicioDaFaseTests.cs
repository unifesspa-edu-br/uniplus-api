namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static VersoesPublicadasDeTeste;

public sealed class ChamadaPublicadaNoInicioDaFaseTests
{
    [Fact(DisplayName = "A chamada inicia a fase no instante da publicação, sem iniciar a avaliação nela")]
    public void Chamada_IniciaAFaseNaPublicacao()
    {
        FaseDaVersaoPublicada fase = UmaFase() with { Chave = "habilitacao" };
        FasesDaVersaoPublicada versao = Versao(fase);
        InicioDasFases inicio = Inicio([versao], Publicadas(new ChamadaPublicadaNaFase("habilitacao", versao.VersaoId, Abertura)));

        inicio.FasesIniciadas(Abertura.AddTicks(-1)).Should().BeEmpty();
        inicio.ChavesComChamada(Abertura.AddTicks(-1)).Should().BeEmpty();
        inicio.FasesIniciadas(Abertura).Should().Equal(fase.TipoFaseOrigemId);
        inicio.ChavesComChamada(Abertura).Should().Equal("habilitacao");
        inicio.FasesProdutoras(Abertura).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase da chamada é a da chave na versão que ela fixou, mesmo depois de outra versão")]
    public void Chamada_UsaAVersaoFixada()
    {
        FaseDaVersaoPublicada fixada = UmaFase() with { Chave = "habilitacao" };
        FasesDaVersaoPublicada primeira = Versao(fixada, substituidaEm: Abertura);
        FasesDaVersaoPublicada segunda = Versao(UmaFase() with { Chave = "outra" }, vigenteAPartirDe: Abertura);
        InicioDasFases inicio = Inicio([segunda, primeira], Publicadas(new ChamadaPublicadaNaFase("habilitacao", primeira.VersaoId, Abertura.AddDays(1))));

        inicio.FasesIniciadas(Abertura.AddDays(1)).Should().Equal(fixada.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A chamada anterior à conclusão da fase que antecede a dela não inicia a fase, como os demais registros")]
    public void Chamada_ComAnteriorPorConcluir_NaoIniciaAFase()
    {
        FaseDaVersaoPublicada habilitacao = UmaFase() with { Chave = "habilitacao" };
        FasesDaVersaoPublicada versao = VersaoComFases([UmaFase(), habilitacao]);
        InicioDasFases inicio = Inicio([versao], Publicadas(new ChamadaPublicadaNaFase("habilitacao", versao.VersaoId, Abertura)));

        inicio.FasesIniciadas(Abertura).Should().BeEmpty();
        inicio.ChavesComChamada(Abertura).Should().Equal("habilitacao");
    }

    private static DadosDoInicioDasFases Publicadas(params ChamadaPublicadaNaFase[] chamadas) => SemDados with { Chamadas = chamadas };
}
