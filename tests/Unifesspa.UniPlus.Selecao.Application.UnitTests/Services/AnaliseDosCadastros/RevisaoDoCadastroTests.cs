namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RevisaoDoCadastroTests
{
    private const uint Versao = 731;
    private static readonly Guid Primeiro = Guid.Parse("01990000-0000-7000-8000-000000000001");
    private static readonly Guid Segundo = Guid.Parse("01990000-0000-7000-8000-000000000002");
    private static readonly Guid Escolha = Guid.Parse("01990000-0000-7000-8000-000000000003");
    private static readonly Guid OutraEscolha = Guid.Parse("01990000-0000-7000-8000-000000000004");

    [Fact]
    public void ETagDe_ComprovantesEmOutraOrdem_EOMesmo() =>
        RevisaoDoCadastro.ETagDe(Versao, [Segundo, Primeiro], null).Should()
            .Be(RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo], null));

    [Fact]
    public void ETagDe_ComprovanteRepetido_ContaUmaVez() =>
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Primeiro], null).Should().Be(RevisaoDoCadastro.ETagDe(Versao, [Primeiro], null));

    // O valor escrito por extenso é o calculado antes de existir a escolha da lista.
    [Fact(DisplayName = "Sem lista de conferência escolhida, o ETag do cadastro não muda")]
    public void ETagDe_SemEscolhaDeLista_EODeSempre() =>
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro], null).Should()
            .Be("\"5fbdf12e132d8c8b73fd138495e47ff390a939f1dfa0a1cf2046ab69d8bbecbc\"");

    [Fact]
    public void ETagDe_CadaMudancaDaAvaliacaoDoEnvioOuDaLista_ProduzOutroValor()
    {
        string[] valores =
        [
            RevisaoDoCadastro.ETagDe(Versao, [], null),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro], null),
            RevisaoDoCadastro.ETagDe(Versao, [Segundo], null),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo], null),
            RevisaoDoCadastro.ETagDe(Versao + 1, [Primeiro, Segundo], null),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo], Escolha),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo], OutraEscolha),
        ];

        valores.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ExigirPrecondicao_AusenteOuCuringa_PedeAVersaoDoCadastro()
    {
        Result[] recusados =
        [
            RevisaoDoCadastro.ExigirPrecondicao(PrecondicaoIfMatch.Ausente),
            RevisaoDoCadastro.ExigirPrecondicao(PrecondicaoIfMatch.Curinga),
        ];

        recusados.Should().AllSatisfy(static recusa => recusa.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoRequerida));
    }

    [Fact]
    public void ExigirPrecondicao_ComEntityTag_Aceita() =>
        RevisaoDoCadastro.ExigirPrecondicao(PrecondicaoIfMatch.DeTags(["\"qualquer\""])).IsSuccess.Should().BeTrue();

    [Fact]
    public void ETagDe_QualquerCadastro_EUmaMarcaForteQueNaoMostraAVersao() =>
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro], null).Should().MatchRegex("^\"[0-9a-f]{64}\"$");
}
