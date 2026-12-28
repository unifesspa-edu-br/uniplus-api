namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class CausasDaInscricaoNoCalculoTests
{
    [Fact(DisplayName = "As mesmas causas em outra ordem de regras e outra versão do edital são iguais")]
    public void De_RegrasEmOutraOrdem_MesmasCausas()
    {
        CausasDaInscricaoNoCalculo? primeira = Causas([Corte, Falta]);
        CausasDaInscricaoNoCalculo? segunda = Causas([Falta, Corte], numero: 2);

        primeira.Should().Be(segunda);
        (primeira == segunda).Should().BeTrue();
        primeira!.GetHashCode().Should().Be(segunda!.GetHashCode());
    }

    [Fact(DisplayName = "Parâmetro ou versão da regra diferente muda as causas")]
    public void De_ParametroOuVersaoDaRegraDiferente_CausasDiferentes()
    {
        CausasDaInscricaoNoCalculo? original = Causas([Corte]);

        original.Should().NotBe(Causas([Eliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 450m))]));
        original.Should().NotBe(Causas([Eliminacao(Corte.Parametros, "v2")]));
        original.Should().NotBe(Causas([Falta]));
    }

    [Fact(DisplayName = "A comparação distingue o corte oculto pela falta à Redação")]
    public void De_CorteOcultoNaLista_DistingueAsCausas()
    {
        RegraEliminacao[] comCorte = [Falta, Corte];
        RegraEliminacao[] semCorte = [Falta];
        ParticipacaoNoCalculo com = Participacao(comCorte, faltando: true);
        ParticipacaoNoCalculo sem = Participacao(semCorte, faltando: true);
        CausasDaInscricaoNoCalculo? primeira = CausasDaInscricaoNoCalculo.De(
            [(Identidade(1), com)], Avaliacao(comCorte));
        CausasDaInscricaoNoCalculo? segunda = CausasDaInscricaoNoCalculo.De(
            [(Identidade(1), sem)], Avaliacao(semCorte));

        CausasDaEliminacaoNoCurso.Da(com, Avaliacao(comCorte)).Causas.Should().Equal(CausasDaEliminacaoNoCurso.Da(sem, Avaliacao(semCorte)).Causas);
        primeira.Should().NotBe(segunda);
    }

    [Fact(DisplayName = "O identificador da etapa não muda as causas")]
    public void De_OutraEtapa_MesmasCausas() =>
        Causas([Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(Identidade(7), 400m))])
            .Should().Be(Causas([Eliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(Identidade(8), 400m))]));

    [Fact(DisplayName = "Curso, edição ou situação diferente muda as causas")]
    public void De_CursoEdicaoOuSituacaoDiferente_CausasDiferentes()
    {
        CausasDaInscricaoNoCalculo? original = Causas([Corte]);

        original.Should().NotBe(Causas([Corte], curso: 2));
        original.Should().NotBe(Causas([Corte], ano: 2024));
        original.Should().NotBe(Causas([Corte], semResultado: true));
    }

    [Fact(DisplayName = "Nota diferente com a mesma causa mantém as causas iguais")]
    public void De_NotaDiferente_MesmasCausas() => Causas([Corte], nota: 300m).Should().Be(Causas([Corte], nota: 350m));

    [Fact(DisplayName = "Sem participação ou sem eliminação em todos os cursos não há causas")]
    public void De_SemEliminacaoEmTodos_NaoHaCausas()
    {
        CausasDaInscricaoNoCalculo.De([], Avaliacao(Corte)).Should().BeNull();
        ParticipacaoNoCalculo eliminada = Participacao([Corte]);
        ParticipacaoNoCalculo classificavel = Participacao([Corte], classificavel: true);

        CausasDaInscricaoNoCalculo.De([(Identidade(1), eliminada), (Identidade(2), classificavel)], Avaliacao(Corte)).Should().BeNull();
    }

    [Fact(DisplayName = "A representação em texto não mostra as causas")]
    public void ToString_ComCausas_NaoMostraDados() =>
        Causas([Corte])!.ToString().Should().Be("Causas da inscrição no cálculo");

    private static CausasDaInscricaoNoCalculo? Causas(
        RegraEliminacao[] regras, int curso = 1, int ano = 2025, decimal nota = 380m, bool semResultado = false, int numero = 1) =>
        CausasDaInscricaoNoCalculo.De([(Identidade(curso), Participacao(regras, ano, nota, semResultado, numero))], Avaliacao(regras));

    private static ParticipacaoNoCalculo Participacao(
        RegraEliminacao[] regras, int ano = 2025, decimal nota = 380m, bool semResultado = false, int numero = 1, bool classificavel = false, bool faltando = false)
    {
        EliminacaoAtingida[] eliminacoes = [.. regras.Select(static (regra, posicao) => new EliminacaoAtingida(posicao, regra.Regra, regra.Parametros))];
        EdicaoDoEnemNaOferta notas = semResultado ? SemResultado(ano) : faltando ? FaltandoARedacao(ano) : ComNota(nota, ano);
        EdicaoDoEnemComparada edicao = new(notas, semResultado ? null : new(nota, nota, false), eliminacoes);
        ParticipacaoNaClassificacao pessoa = new(Identidade(Helena), 1, ["AC"], new([edicao], null),
            classificavel ? new(700m, 700m, false) : null, null, false);
        ClassificacaoDaOferta oferta = new(Identidade(1), [pessoa], [new("AC", 1, 1, 0, 0, 0, null)], [], null);
        return Registrar(oferta, numero).Ofertas.Single().Participacoes.Single();
    }

    private static CalculoDaClassificacao Registrar(ClassificacaoDaOferta oferta, int numero) => CalculoDaClassificacao.Registrar(
        OcorrenciaDoItemDoEdital.Criar(ApoioDoCalculoDaClassificacao.Processo, "resultado-preliminar", 2), numero,
        new(Identidade(9000 + numero), ApoioDoCalculoDaClassificacao.Etapa, ApoioDoCalculoDaClassificacao.ResumoDeTeste),
        new ClassificacaoInterrompidaPorEmpate([oferta]), new("conta-do-ceps", "Servidora de Teste", ApoioDoCalculoDaClassificacao.Instante));
}
