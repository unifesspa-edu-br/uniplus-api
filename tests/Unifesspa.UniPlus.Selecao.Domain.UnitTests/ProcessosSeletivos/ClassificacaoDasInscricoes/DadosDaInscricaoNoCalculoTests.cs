namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DadosDaInscricaoNoCalculoTests
{
    [Fact(DisplayName = "O texto dos dados da inscrição traz só a identidade dela")]
    public void ToString_SoAIdentidade()
    {
        Guid inscricao = Guid.CreateVersion7();
        DadosDaInscricaoNoCalculo dados = new(inscricao, "00000101", OpcoesDeCursoDaInscricao.Reidratar(Guid.CreateVersion7(), null),
            new Dictionary<Guid, IReadOnlySet<string>>(), [], new DateOnly(2001, 2, 3), new Dictionary<string, DadoResolvido>());

        dados.ToString().Should().Be($"Inscrição {inscricao}");
    }
}
