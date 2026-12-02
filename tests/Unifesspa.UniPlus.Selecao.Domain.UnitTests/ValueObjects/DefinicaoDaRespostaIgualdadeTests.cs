namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDaRespostaIgualdadeTests
{
    [Fact]
    public void Equals_OpcoesEmConjuntosDistintos_ComparaConteudoSemConsiderarOrdem()
    {
        DefinicaoDaResposta primeira = Definicao("A", "B");
        DefinicaoDaResposta mesmaOrdem = Definicao("A", "B");
        DefinicaoDaResposta outraOrdem = Definicao("B", "A");
        primeira.Should().Be(mesmaOrdem).And.Be(outraOrdem);
        primeira.GetHashCode().Should().Be(mesmaOrdem.GetHashCode()).And.Be(outraOrdem.GetHashCode());
        primeira.Should().NotBe(Definicao("A", "C"));
    }

    [Fact]
    public void Equals_OpcoesNulasOuVazias_DistingueAusenciaDeConjuntoVazio()
    {
        DefinicaoDaResposta semOpcoes = new(TipoDoValorDeResposta.Opcao, false, false);
        semOpcoes.Should().Be(semOpcoes with { }).And.NotBe(Definicao());
    }

    [Fact]
    public void Equals_MembrosDiferentes_DistingueCadaPropriedade()
    {
        DefinicaoDaResposta original = Definicao("A");
        DefinicaoDaResposta[] diferentes = [original with { Tipo = TipoDoValorDeResposta.Texto },
            original with { Multivalorado = true }, original with { Identificador = true }, original with { Formato = "LIVRE" },
            original with { CifraIndividual = true }, original with { PossuiOpcoesDeclaradas = true },
            original with { QuantidadeMinimaDeEscolhas = 1 }, original with { QuantidadeMaximaDeEscolhas = 1 }];
        diferentes.Should().OnlyContain(definicao => !original.Equals(definicao));
    }

    private static DefinicaoDaResposta Definicao(params string[] opcoes) =>
        new(TipoDoValorDeResposta.Opcao, false, false) { OpcoesPermitidas = new HashSet<string>(opcoes, StringComparer.Ordinal) };
}
