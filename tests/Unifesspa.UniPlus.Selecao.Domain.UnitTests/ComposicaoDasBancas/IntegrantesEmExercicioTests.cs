namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class IntegrantesEmExercicioTests
{
    private const int Hoje = 10;
    private const FuncaoNaBanca Presidencia = FuncaoNaBanca.Presidencia;
    private const FuncaoNaBanca Vice = FuncaoNaBanca.VicePresidencia;
    private const FuncaoNaBanca Integrante = FuncaoNaBanca.Integrante;
    private readonly BancaDeTeste _banca = new();

    [Fact(DisplayName = "A presidência vem primeiro, a vice em segundo e os demais em ordem alfabética, sem distinguir acento nem caixa")]
    public void Ordem_PresidenciaViceEDemais()
    {
        DesignacaoNaBanca[] titulares = [Titular("bruno"), Titular("Ágata"), Titular("Carla"), Titular("Davi", Vice), Titular("Zilda", Presidencia)];

        Integrantes(titulares).Should().Equal(
            ("Zilda", Presidencia), ("Davi", Vice), ("Ágata", Integrante), ("bruno", Integrante), ("Carla", Integrante));
    }

    [Fact(DisplayName = "Sem vice, os demais vêm logo depois da presidência, e quem não tem nome gravado continua na lista, por último")]
    public void SemViceESemNome() =>
        Integrantes(_banca.Titular("sem-nome"), Titular("Carla"), Titular("Zilda", Presidencia))
            .Should().Equal(("Zilda", Presidencia), ("Carla", Integrante), (null, Integrante));

    [Fact(DisplayName = "Duas pessoas de mesmo nome aparecem as duas")]
    public void MesmoNome_DuasPessoas()
    {
        _banca.Nomear("a", "Carla");
        _banca.Nomear("b", "Carla");

        Integrantes(_banca.Titular("a"), _banca.Titular("b")).Should().Equal(("Carla", Integrante), ("Carla", Integrante));
    }

    [Fact(DisplayName = "Durante a substituição, a vice exerce a presidência e quem a substitui exerce a vice-presidência")]
    public void VicePelaPresidencia_ComSuplenteNoLugarDela()
    {
        DesignacaoNaBanca vice = Titular("Davi", Vice);
        DesignacaoNaBanca suplente = Suplente("Bruno");
        _banca.Substituir(Titular("Zilda", Presidencia), vice, Hoje - 1, Hoje + 1);
        _banca.Substituir(vice, suplente, Hoje - 1, Hoje + 1);

        Integrantes(suplente, vice).Should().Equal(("Davi", Presidencia), ("Bruno", Vice));
    }

    [Theory(DisplayName = "O suplente em exercício vem com a função de quem ele substitui")]
    [InlineData(Vice)]
    [InlineData(Integrante)]
    public void SuplenteEmExercicio(FuncaoNaBanca funcao)
    {
        DesignacaoNaBanca suplente = Suplente("Bruno");
        _banca.Substituir(Titular("Davi", funcao), suplente, Hoje - 1, Hoje + 1);

        Integrantes(suplente).Should().Equal(("Bruno", funcao));
    }

    [Theory(DisplayName = "A função de quem é substituído vale do início da substituição até antes do fim dela")]
    [InlineData(Hoje - 1, Vice)]
    [InlineData(Hoje, Presidencia)]
    [InlineData(Hoje + 1, Presidencia)]
    [InlineData(Hoje + 2, Vice)]
    public void ForaDaSubstituicao_FuncaoPropria(int dia, FuncaoNaBanca exercida)
    {
        DesignacaoNaBanca vice = Titular("Davi", Vice);
        _banca.Substituir(Titular("Zilda", Presidencia), vice, Hoje, Hoje + 2);

        NoDia(dia, vice).Should().Equal(("Davi", exercida));
    }

    [Fact(DisplayName = "Só aparece quem foi informado, ainda que a composição tenha outros titulares")]
    public void SoQuemFoiInformado()
    {
        Titular("Carla");

        Integrantes(Titular("Zilda", Presidencia)).Should().Equal(("Zilda", Presidencia));
        Integrantes().Should().BeEmpty();
    }

    private DesignacaoNaBanca Titular(string nome, FuncaoNaBanca funcao = Integrante)
    {
        _banca.Nomear(nome, nome);
        return _banca.Titular(nome, funcao);
    }

    private DesignacaoNaBanca Suplente(string nome)
    {
        _banca.Nomear(nome, nome);
        return _banca.Suplente(nome);
    }

    private IEnumerable<(string? Nome, FuncaoNaBanca Funcao)> Integrantes(params DesignacaoNaBanca[] emExercicio) => NoDia(Hoje, emExercicio);

    private IEnumerable<(string? Nome, FuncaoNaBanca Funcao)> NoDia(int dia, params DesignacaoNaBanca[] emExercicio) =>
        _banca.Composicao.IntegrantesEmExercicio(emExercicio, BancaDeTeste.Dia(dia)).Select(static integrante => (integrante.Nome, integrante.Funcao));
}
