namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentificacaoDasEntradasTests
{
    private const string Resumo = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static readonly Guid Versao = Guid.NewGuid();
    private static readonly Guid Etapa = Guid.NewGuid();

    [Fact]
    public void Construtor_EntradasValidas_PreservaValores()
    {
        IdentificacaoDasEntradas entradas = new(Versao, Etapa, Resumo);

        (entradas.VersaoConfiguracaoId, entradas.EtapaId, entradas.Resumo).Should().Be((Versao, Etapa, Resumo));
    }

    [Fact]
    public void Construtor_SemVersaoOuEtapa_Recusa()
    {
        Action semVersao = static () => _ = new IdentificacaoDasEntradas(Guid.Empty, Etapa, Resumo);
        Action semEtapa = static () => _ = new IdentificacaoDasEntradas(Versao, Guid.Empty, Resumo);

        semVersao.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("versaoConfiguracaoId");
        semEtapa.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("etapaId");
    }

    [Theory(DisplayName = "O resumo tem 64 dígitos hexadecimais em minúsculas")]
    [InlineData("")]
    [InlineData("0123456789abcdef")]
    [InlineData("0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    public void Construtor_ResumoForaDoFormato_Recusa(string resumo)
    {
        Action criar = () => _ = new IdentificacaoDasEntradas(Versao, Etapa, resumo);

        criar.Should().Throw<ArgumentException>().WithParameterName(nameof(resumo));
    }
}
