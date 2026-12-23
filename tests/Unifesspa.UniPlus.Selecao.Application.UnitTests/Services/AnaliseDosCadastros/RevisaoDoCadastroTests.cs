namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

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
    public void ETagDe_QualquerCadastro_EUmaMarcaForteQueNaoMostraAVersao() =>
        RevisaoDoCadastro.ETagDe(Versao, [Primeiro]).Should().MatchRegex("^\"[0-9a-f]{64}\"$");
}
