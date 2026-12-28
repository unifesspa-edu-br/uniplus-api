namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class CausasDaEliminacaoNoCursoTests
{
    private static readonly RegraEliminacao Zero = ZeroNaVersao("v1");
    private const string CorteRedacao = "Obteve pontuação inferior a 400 na Redação do ENEM.";
    private const string FaltaNaProva = "Faltou em pelo menos um dia de prova do ENEM.";
    private const string ZeroNasAreas = "Obteve nota zero em pelo menos uma das quatro áreas temáticas do ENEM.";

    [Fact(DisplayName = "O corte da Redação aparece quando o edital não tem regra de falta")]
    public void Da_SemRegraDeFalta_MostraOCorte()
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(Corte);
        VagasDeclaradas vagas = OfertasDeTeste.Vagas([new("AC", 1)]);
        ClassificacaoCalculada resultado = ClassificacaoDoProcesso.Calcular(
            RegrasDaClassificacaoDoProcesso.Da(avaliacao, vagas), [Pessoa(Helena, FaltandoARedacao())])
            .Should().BeAssignableTo<ClassificacaoCalculada>().Which;
        ParticipacaoNoCalculo participacao = ApoioDoCalculoDaClassificacao.Registrar(resultado).Ofertas.Single().Participacoes.Single();

        CausasDaEliminacaoNoCurso.Da(participacao, avaliacao).Causas.Should().Equal("Obteve pontuação inferior a 400 na Redação do ENEM.");
    }

    [Fact(DisplayName = "Zero só na Redação com corte mostra apenas o corte")]
    public void Da_ZeroNaRedacaoComCorte_MostraCorte() =>
        Causas([Corte, Zero], ComRedacao(0m, 500m)).Should().Equal(CorteRedacao);

    [Fact(DisplayName = "Zero só na Redação sem corte mostra o zero na Redação")]
    public void Da_ZeroNaRedacaoSemCorte_MostraZeroNaRedacao() =>
        Causas([Zero], ComRedacao(0m, 500m)).Should().Equal("Obteve nota zero na Redação do ENEM.");

    [Fact(DisplayName = "Zero na Redação e em outra área mostra corte e zero")]
    public void Da_ZeroNaRedacaoEOutraArea_MostraDuasCausas() =>
        Causas([Corte, Zero], ComNotas(PesosIguais, [0m, 0m, 500m, 500m, 500m])).Should().Equal(CorteRedacao, ZeroNasAreas);

    [Fact(DisplayName = "Falta à Redação esconde o corte da prova ausente")]
    public void Da_FaltaNaRedacao_MostraFalta() =>
        Causas([Corte, Falta], FaltandoARedacao()).Should().Equal(FaltaNaProva);

    [Fact(DisplayName = "Falta em outra prova preserva o corte da Redação presente")]
    public void Da_FaltaEmOutraProvaERedacaoBaixa_MostraDuasCausas() =>
        Causas([Corte, Falta], FaltandoEmMatematica(300m, 500m)).Should().Equal(FaltaNaProva, CorteRedacao);

    [Fact(DisplayName = "Falta em Matemática esconde o corte da prova ausente")]
    public void Da_FaltaEmMatematica_EscondeCorteDaAreaAusente()
    {
        RegraEliminacao corte = Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 400m));

        Causas([corte, Falta], FaltandoEmMatematica(500m, 500m)).Should().Equal(FaltaNaProva);
    }

    [Fact(DisplayName = "Falta em outra prova preserva o zero obtido em área presente")]
    public void Da_FaltaEZeroObtido_MostraDuasCausas() =>
        Causas([Falta, Zero], FaltandoEmMatematica(500m, 0m)).Should().Equal(FaltaNaProva, ZeroNasAreas);

    [Fact(DisplayName = "Sem regra de falta o corte da prova ausente continua na lista")]
    public void Da_FaltaSemRegra_MostraCorteDaProvaAusente() =>
        Causas([Corte], FaltandoARedacao()).Should().Equal(CorteRedacao);

    [Fact(DisplayName = "Causas de edições diferentes aparecem juntas")]
    public void Da_CausasEmEdicoesDiferentes_MostraAmbas() =>
        Causas([Corte, Falta], FaltandoARedacao(2024), ComRedacao(300m, 500m)).Should().Equal(FaltaNaProva, CorteRedacao);

    [Fact(DisplayName = "Edição sem resultado não aparece quando outra tem resultado")]
    public void Da_UmaEdicaoSemResultado_MostraCausaDaOutra() =>
        Causas([Corte], SemResultado(2024), ComRedacao(300m, 500m)).Should().Equal(CorteRedacao);

    [Fact(DisplayName = "Todas as edições sem resultado mostram uma única causa")]
    public void Da_TodasAsEdicoesSemResultado_MostraSemResultado() =>
        Causas([Falta], SemResultado(2024), SemResultado()).Should()
            .Equal("Notas do ENEM não localizadas para nenhuma das edições informadas na inscrição.");

    [Fact(DisplayName = "O corte informa a área e o mínimo declarados sem zeros finais")]
    public void Da_CorteEmOutraArea_MostraAreaEMinimo()
    {
        RegraEliminacao corte = Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 450.50m));

        Causas([corte], ComNota(300m)).Should().Equal("Obteve pontuação inferior a 450,5 em Matemática e suas Tecnologias do ENEM.");
    }

    private static IReadOnlyList<string> Causas(RegraEliminacao[] regras, params EdicaoDoEnemNaOferta[] edicoes)
    {
        AvaliacaoDeclarada avaliacao = Avaliacao(regras);
        VagasDeclaradas vagas = OfertasDeTeste.Vagas([new("AC", 1)]);
        ClassificacaoCalculada resultado = ClassificacaoDoProcesso.Calcular(
            RegrasDaClassificacaoDoProcesso.Da(avaliacao, vagas), [Pessoa(Helena, edicoes)])
            .Should().BeAssignableTo<ClassificacaoCalculada>().Which;
        ParticipacaoNoCalculo participacao = ApoioDoCalculoDaClassificacao.Registrar(resultado).Ofertas.Single().Participacoes.Single();
        return CausasDaEliminacaoNoCurso.Da(participacao, avaliacao).Causas;
    }

    private static EdicaoDoEnemNaOferta FaltandoEmMatematica(decimal redacao, decimal linguagens)
    {
        EdicaoDoEnemNaOferta edicao = ComNotas(PesosIguais, [redacao, linguagens, 0m, 500m, 500m]);
        return new(edicao.Edicao, edicao.Retorno, edicao.Media, [.. edicao.Areas.Select(static area =>
            area.AreaCodigo == AreaDoEnem.Matematica ? area with { Situacao = SituacaoDaProvaNoEnem.Ausente } : area)]);
    }
}
