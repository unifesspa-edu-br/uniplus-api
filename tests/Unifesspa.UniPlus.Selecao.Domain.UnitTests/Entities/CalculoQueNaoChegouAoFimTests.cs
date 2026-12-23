namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static ApoioDoCalculoDaClassificacao;

public sealed class CalculoQueNaoChegouAoFimTests
{
    [Fact(DisplayName = "O cálculo concluído não é recusado")]
    public void RecusaPorNaoTerChegadoAoFim_Concluido_Nula() => Registrar(Concluida()).RecusaPorNaoTerChegadoAoFim().Should().BeNull();

    [Fact(DisplayName = "O cálculo interrompido diz quantos cursos têm empate e quantas vagas não foram calculadas")]
    public void RecusaPorNaoTerChegadoAoFim_InterrompidoPorEmpate_DizAsQuantidades()
    {
        DomainError? recusa = Registrar(Interrompida()).RecusaPorNaoTerChegadoAoFim();

        recusa!.Code.Should().Be(ParecerDaClassificacaoErrorCodes.CalculoNaoChegouAoFim);
        recusa.Message.Should().Be("Há 1 curso(s) com empate sem decisão na última vaga e 1 vaga(s) não calculada(s).");
    }
}
