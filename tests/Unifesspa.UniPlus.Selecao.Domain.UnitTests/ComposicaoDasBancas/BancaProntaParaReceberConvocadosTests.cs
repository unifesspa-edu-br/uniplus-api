namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class BancaProntaParaReceberConvocadosTests
{
    private const int Hoje = 10;
    private static readonly ComposicaoDeclarada TresComPresidencia = new(3, 3, 2, ExigePresidencia: true, AdmiteVice: true);
    private readonly BancaDeTeste _banca = new();

    [Fact(DisplayName = "Com os titulares exigidos e a presidência, a banca está pronta sem suplente nem vice-presidência")]
    public void Pronta_ComTitularesEPresidencia()
    {
        PresidenciaE("b", "c");

        Pronta(TresComPresidencia).Should().BeTrue();
    }

    [Fact(DisplayName = "Sem um dos titulares exigidos, a banca não está pronta, e o suplente que não substitui ninguém não conta")]
    public void NaoPronta_FaltaTitular()
    {
        PresidenciaE("b");
        _banca.Suplente("c");

        Pronta(TresComPresidencia).Should().BeFalse();
        _banca.Composicao.OQueFaltaParaReceber(TresComPresidencia, BancaDeTeste.Dia(Hoje))
            .Should().Be(new FaltaNaBanca(1, false));
    }

    [Fact]
    public void OQueFalta_SemPessoas_InformaQuantidadeEPresidencia()
    {
        _banca.Composicao.OQueFaltaParaReceber(TresComPresidencia, BancaDeTeste.Dia(Hoje))
            .Should().Be(new FaltaNaBanca(3, true));
        TresComPresidencia.OQueFalta(1, false).Should().Be(new FaltaNaBanca(2, true));
    }

    [Fact(DisplayName = "A presidência só é exigida da banca de que o edital a exige")]
    public void Presidencia_SoQuandoExigida()
    {
        foreach (string conta in new[] { "a", "b", "c" }) _banca.Titular(conta);

        Pronta(TresComPresidencia).Should().BeFalse();
        Pronta(TresComPresidencia with { ExigePresidencia = false }).Should().BeTrue();
    }

    [Fact(DisplayName = "A designação que ainda vai começar só conta a partir do início dela")]
    public void DesignacaoFutura_SoContaDepoisDoInicio()
    {
        PresidenciaE("b");
        _banca.Titular("c", de: Hoje + 5);

        Pronta(TresComPresidencia).Should().BeFalse();
        Pronta(TresComPresidencia, Hoje + 4).Should().BeFalse();
        Pronta(TresComPresidencia, Hoje + 5).Should().BeTrue();
    }

    [Fact(DisplayName = "A linha em montagem não conta")]
    public void NaoPronta_ComLinhaEmMontagem()
    {
        PresidenciaE("b");
        _banca.TitularEmMontagem("c");

        Pronta(TresComPresidencia).Should().BeFalse();
    }

    [Fact(DisplayName = "A designação revogada não conta")]
    public void NaoPronta_ComDesignacaoRevogada()
    {
        PresidenciaE("b");
        _banca.Revogar(_banca.Titular("c"), Hoje - 1);

        Pronta(TresComPresidencia).Should().BeFalse();
    }

    [Fact(DisplayName = "A designação terminada não conta")]
    public void NaoPronta_ComDesignacaoTerminada()
    {
        PresidenciaE("b");
        _banca.Titular("c", ate: Hoje - 1);

        Pronta(TresComPresidencia).Should().BeFalse();
    }

    [Fact(DisplayName = "A pessoa com duas designações conta como uma titular")]
    public void MesmaPessoaEmDoisPeriodos_ContaUmaVez()
    {
        PresidenciaE();
        _banca.Titular("b", ate: Hoje + 5);
        _banca.Titular("b", de: Hoje + 5);

        Pronta(TresComPresidencia).Should().BeFalse();
    }

    [Fact(DisplayName = "O vice em exercício ocupa a presidência, e a banca continua pronta")]
    public void Pronta_ComOViceEmExercicio()
    {
        DesignacaoNaBanca presidencia = PresidenciaE("c");
        _banca.Substituir(presidencia, _banca.Titular("vice", FuncaoNaBanca.VicePresidencia), Hoje - 1, Hoje + 1);

        Pronta(TresComPresidencia).Should().BeTrue();
    }

    [Fact(DisplayName = "Sem quem exerça a presidência, a banca não está pronta, ainda que tenha vice e os titulares exigidos")]
    public void NaoPronta_ViceSemSubstituicaoRegistrada()
    {
        _banca.Titular("presidencia", FuncaoNaBanca.Presidencia, ate: Hoje - 1);
        _banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        foreach (string conta in new[] { "b", "c" }) _banca.Titular(conta);

        Pronta(TresComPresidencia).Should().BeFalse();
    }

    [Fact(DisplayName = "O suplente em exercício conta pelo lugar do titular substituído")]
    public void Pronta_ComOSuplenteEmExercicio()
    {
        PresidenciaE("b");
        _banca.Substituir(_banca.Titular("c"), _banca.Suplente("suplente"), Hoje - 1, Hoje + 1);

        Pronta(TresComPresidencia).Should().BeTrue();
    }

    [Fact(DisplayName = "Sem composição declarada, basta um titular")]
    public void SemComposicaoDeclarada_ExigeUmTitular()
    {
        Pronta(null).Should().BeFalse();
        _banca.Titular("a");
        Pronta(null).Should().BeTrue();
    }

    private DesignacaoNaBanca PresidenciaE(params string[] integrantes)
    {
        foreach (string conta in integrantes) _banca.Titular(conta);
        return _banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
    }

    private bool Pronta(ComposicaoDeclarada? declarada, int dia = Hoje) =>
        _banca.Composicao.ProntaParaReceberConvocados(declarada, BancaDeTeste.Dia(dia));
}
