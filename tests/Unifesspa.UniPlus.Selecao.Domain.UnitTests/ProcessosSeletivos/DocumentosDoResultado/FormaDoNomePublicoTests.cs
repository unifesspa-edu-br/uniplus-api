namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

public sealed class FormaDoNomePublicoTests
{
    private const string NomeSocial = "Ariel Drumond";

    [Fact(DisplayName = "Sem configuração de divulgação, ou só com o número, o nome não sai")]
    public void De_SemNomeNaDivulgacao_SemNome()
    {
        FormaDoNomePublico.De(null, RegrasDeNomeAbreviado.Vigente).Should().BeOfType<SemNome>();
        FormaDoNomePublico.De(Divulgacao(), RegrasDeNomeAbreviado.Vigente).Should().BeOfType<SemNome>();
        new SemNome().NomePublico(NomeSocial).Should().BeNull();
    }

    [Fact(DisplayName = "O nome completo divulgado sai inteiro, como o nome de exibição chegou")]
    public void De_Nome_NomeCompleto()
    {
        FormaDoNomePublico forma = FormaDoNomePublico.De(Divulgacao(ConfiguracaoDivulgacao.Nome), null);

        forma.Should().BeOfType<NomeCompleto>();
        forma.NomePublico(NomeSocial).Should().Be(NomeSocial);
    }

    [Fact(DisplayName = "O nome abreviado divulgado sai pela regra congelada")]
    public void De_NomeAbreviado_Abrevia()
    {
        FormaDoNomePublico forma = FormaDoNomePublico.De(Divulgacao(ConfiguracaoDivulgacao.NomeAbreviado), RegrasDeNomeAbreviado.Vigente);

        forma.Should().Be(new NomeAbreviado(RegrasDeNomeAbreviado.Vigente));
        forma.NomePublico(NomeSocial).Should().Be("A. Drumond");
    }

    [Theory(DisplayName = "O nome abreviado sem regra de abreviação conhecida é recusado")]
    [InlineData(null)]
    [InlineData("regra_desconhecida")]
    public void De_NomeAbreviadoSemRegra_Recusa(string? regra) =>
        FluentActions.Invoking(() => FormaDoNomePublico.De(Divulgacao(ConfiguracaoDivulgacao.NomeAbreviado), regra))
            .Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Abreviar por regra desconhecida recusa, sem levar o nome à mensagem")]
    public void NomePublico_RegraDesconhecida_Recusa() =>
        FluentActions.Invoking(() => new NomeAbreviado("regra_desconhecida").NomePublico(NomeSocial))
            .Should().Throw<ArgumentException>().Which.Message.Should().NotContain("Drumond");

    private static ConfiguracaoDivulgacao Divulgacao(params string[] campos) =>
        ConfiguracaoDivulgacao.Criar([ConfiguracaoDivulgacao.NumeroInscricao, .. campos], "Norma específica do processo.").Value!;
}
