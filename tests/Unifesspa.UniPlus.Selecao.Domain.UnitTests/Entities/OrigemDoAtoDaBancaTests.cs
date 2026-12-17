namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OrigemDoAtoDaBancaTests
{
    private static readonly Guid Fase = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Versao = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Banca = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact(DisplayName = "conserva o tipo da fase, a versão da configuração e a banca")]
    public void Criar_ValoresReais_ConservaOsTres()
    {
        OrigemDoAtoDaBanca origem = new(Fase, Versao, Banca);

        origem.TipoFaseOrigemId.Should().Be(Fase);
        origem.VersaoConfiguracaoId.Should().Be(Versao);
        origem.BancaId.Should().Be(Banca);
    }

    [Theory(DisplayName = "recusa identificador vazio em qualquer um dos três")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Criar_IdentificadorVazio_Recusa(int posicao)
    {
        Guid[] valores = [Fase, Versao, Banca];
        valores[posicao] = Guid.Empty;

        ((Action)(() => _ = new OrigemDoAtoDaBanca(valores[0], valores[1], valores[2]))).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "duas origens com os mesmos valores são iguais")]
    public void Igualdade_MesmosValores_SaoIguais() =>
        new OrigemDoAtoDaBanca(Fase, Versao, Banca).Should().Be(new OrigemDoAtoDaBanca(Fase, Versao, Banca));
}
