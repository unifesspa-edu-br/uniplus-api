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

    [Fact]
    public void ETagDe_ComprovantesEmOutraOrdem_EOMesmo() =>
        RevisaoDoCadastro.ETagDe(Versao, [Segundo, Primeiro]).Should().Be(RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo]));

    [Fact]
    public void ETagDe_ComprovanteRepetido_ContaUmaVez() =>
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Primeiro]).Should().Be(RevisaoDoCadastro.ETagDe(Versao, [Primeiro]));

    [Fact]
    public void ETagDe_CadaMudancaDaAvaliacaoOuDoEnvio_ProduzOutroValor()
    {
        string[] valores =
        [
            RevisaoDoCadastro.ETagDe(Versao, []),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro]),
            RevisaoDoCadastro.ETagDe(Versao, [Segundo]),
            RevisaoDoCadastro.ETagDe(Versao, [Primeiro, Segundo]),
            RevisaoDoCadastro.ETagDe(Versao + 1, [Primeiro, Segundo]),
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
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro]).Should().MatchRegex("^\"[0-9a-f]{64}\"$");
}
