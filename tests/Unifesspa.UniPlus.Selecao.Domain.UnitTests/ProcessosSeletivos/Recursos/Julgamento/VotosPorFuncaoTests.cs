namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.FuncaoNaBanca;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Os votos registrados e os que faltam em cada função, pelos lugares como ficam depois dos votos já dados.</summary>
public sealed class VotosPorFuncaoTests
{
    private readonly JulgamentoDeTeste _teste = new();

    [Fact(DisplayName = "Sem proposta não há votos nem quem falte votar")]
    public void SemProposta_Vazio() => _teste.VotosPorFuncao().Should().BeEmpty();

    [Fact(DisplayName = "Cada lugar conta como falta até votar, e mudar o voto não conta de novo")]
    public void VotacaoAberta_ContaOVotoUmaVez()
    {
        _teste.Propor();
        _teste.VotosPorFuncao().Should().Equal((Presidencia, 0, 1), (VicePresidencia, 0, 1), (Integrante, 0, 1));

        _teste.Votar(_teste.Integrante, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);

        _teste.VotosPorFuncao().Should().Equal((Presidencia, 0, 1), (VicePresidencia, 0, 1), (Integrante, 1, 0));
    }

    [Fact(DisplayName = "Enquanto o vice substitui a presidência, só o lugar dele falta votar")]
    public void PresidenciaSubstituida_NaoFalta()
    {
        _teste.Propor();
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 1, 5);

        _teste.VotosPorFuncao().Should().Equal((VicePresidencia, 0, 1), (Integrante, 0, 1));
    }

    [Fact(DisplayName = "Se outra pessoa já votou pelo vice, o que falta dele é o voto pelo lugar da presidência")]
    public void SuplenteVotouPeloVice_FaltaOLugarDaPresidencia()
    {
        _teste.Propor();
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 1, 3);
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 3, 6);
        _teste.Votar(_teste.Suplente, Favoravel, dia: 2);

        _teste.VotosPorFuncao(dia: 4).Should().Equal((Presidencia, 0, 1), (VicePresidencia, 1, 0), (Integrante, 0, 1));
    }

    [Fact(DisplayName = "Depois do encerramento ficam os votos registrados, e nenhum falta")]
    public void Encerrada_NenhumFalta()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);

        _teste.VotosPorFuncao().Should().Equal((Presidencia, 1, 0), (Integrante, 1, 0));
    }
}
