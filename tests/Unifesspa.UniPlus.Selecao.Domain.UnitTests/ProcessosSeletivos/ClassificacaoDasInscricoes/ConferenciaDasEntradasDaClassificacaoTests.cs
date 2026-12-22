namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDasEntradasDaClassificacaoTests
{
    private static readonly Guid CursoA = Guid.CreateVersion7();
    private static readonly Guid CursoB = Guid.CreateVersion7();

    [Theory(DisplayName = "Aponta a inscrição sem modalidade em qualquer curso que escolheu, e só nos que escolheu")]
    [InlineData("AC", "AC", false)]
    [InlineData("", "AC", true)]
    [InlineData("AC", "", true)]
    [InlineData("AC", null, false)]
    [InlineData("", null, true)]
    public void InscricoesSemModalidade_OlhaCadaOpcaoEscolhida(string naPrimeira, string? naSegunda, bool aponta)
    {
        DadosDaInscricaoNoCalculo inscricao = Inscricao(naPrimeira, naSegunda);

        IReadOnlyList<Guid> apontadas = ConferenciaDasEntradasDaClassificacao.InscricoesSemModalidade([inscricao]);

        apontadas.Should().Equal(aponta ? [inscricao.InscricaoId] : []);
    }

    [Fact(DisplayName = "O curso escolhido que não veio na leitura das modalidades também é apontado")]
    public void InscricoesSemModalidade_OfertaAusente_Aponta()
    {
        DadosDaInscricaoNoCalculo inscricao = Inscricao("AC", "AC") with { ModalidadesPorOferta = new Dictionary<Guid, IReadOnlySet<string>>() };

        ConferenciaDasEntradasDaClassificacao.InscricoesSemModalidade([inscricao]).Should().Equal(inscricao.InscricaoId);
    }

    private static DadosDaInscricaoNoCalculo Inscricao(string naPrimeira, string? naSegunda)
    {
        Dictionary<Guid, IReadOnlySet<string>> modalidades = new() { [CursoA] = Conjunto(naPrimeira) };
        if (naSegunda is not null) modalidades[CursoB] = Conjunto(naSegunda);
        return new(Guid.CreateVersion7(), "00000001", OpcoesDeCursoDaInscricao.Reidratar(CursoA, naSegunda is null ? null : CursoB),
            modalidades, [], null, new Dictionary<string, DadoResolvido>());
    }

    private static HashSet<string> Conjunto(string modalidade) => modalidade.Length == 0 ? [] : [modalidade];
}
