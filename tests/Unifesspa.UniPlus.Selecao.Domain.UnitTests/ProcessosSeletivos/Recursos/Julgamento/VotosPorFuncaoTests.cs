namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.FuncaoNaBanca;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Os votos registrados e os que faltam em cada função, contados na proposta atual do julgamento.</summary>
public sealed class VotosPorFuncaoTests
{
    private readonly JulgamentoDeTeste _teste = new();

    [Fact(DisplayName = "Sem proposta não há votos nem quem falte votar")]
    public void SemProposta_Vazio() => _teste.VotosPorFuncao().Should().BeEmpty();

    [Fact(DisplayName = "A nova proposta começa sem votos, e falta o de cada lugar")]
    public void NovaProposta_FaltamTodos()
    {
        _teste.Propor();
        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.VotosPorFuncao().Should().Equal((Presidencia, 0, 1), (VicePresidencia, 0, 1), (Integrante, 1, 0));

        _teste.Propor();

        _teste.VotosPorFuncao().Should().Equal((Presidencia, 0, 1), (VicePresidencia, 0, 1), (Integrante, 0, 1));
    }

    [Fact(DisplayName = "Depois do encerramento ficam os votos registrados, e nenhum falta")]
    public void Encerrada_NenhumFalta()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);

        _teste.VotosPorFuncao().Should().Equal((Presidencia, 1, 0), (Integrante, 1, 0));
    }
}
