namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlteracaoDaBancaTests
{
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade");
    private static readonly DateTimeOffset Instante = new(2027, 1, 20, 12, 30, 0, TimeSpan.Zero);

    [Theory(DisplayName = "Registrar um dado que não existe ou que não mudou é erro de programação")]
    [InlineData(DadoDaBanca.Nome, "Banca A", "Banca A")]
    [InlineData(DadoDaBanca.Local, null, null)]
    [InlineData((DadoDaBanca)9, null, "Banca A")]
    public void Registrar_SemMudanca_Lanca(DadoDaBanca dado, string? anterior, string? novo) =>
        FluentActions.Invoking(() => AlteracaoDaBanca.Registrar(Banca, new(dado, anterior, novo), Autora, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("alterado");

    [Fact(DisplayName = "Faltar a banca ou o instante é erro de programação")]
    public void Registrar_SemBancaOuInstante_Lanca()
    {
        ValorAlterado alterado = new(DadoDaBanca.Nome, null, "Banca A");

        FluentActions.Invoking(() => AlteracaoDaBanca.Registrar(Guid.Empty, alterado, Autora, Instante)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => AlteracaoDaBanca.Registrar(Banca, alterado, Autora, default)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
