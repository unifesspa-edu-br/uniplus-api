namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>
/// As colunas da identidade do processo, guardadas na tabela do processo com os mesmos nomes de antes de ela ser um valor da raiz.
/// Não abre conexão: só o modelo.
/// </summary>
public sealed class IdentidadeDoProcessoNoModeloTests
{
    private const string Tabela = "processos_seletivos";
    private const int LarguraDoNome = 300;

    [Theory(DisplayName = "A coluna da identidade é obrigatória")]
    [InlineData("nome")]
    [InlineData("identificador_legivel")]
    [InlineData("origem_candidatos")]
    [InlineData("tipo_processo_origem_id")]
    [InlineData("tipo_processo_codigo")]
    [InlineData("tipo_processo_nome")]
    [InlineData("unidade_administradora_sigla")]
    [InlineData("unidade_administradora_codigo")]
    [InlineData("unidade_administradora_identificador_no_endereco_web")]
    [InlineData("unidade_administradora_nome")]
    [InlineData("unidade_administradora_tipo")]
    public void Coluna_NaoAceitaNulo(string coluna) =>
        ModeloDaSelecao.Colunas(Tabela).Single(c => c.Nome == coluna).Anulavel.Should().BeFalse();

    [Theory(DisplayName = "As colunas da cidade da unidade administradora aceitam nulo, porque a cidade é cópia opcional")]
    [InlineData("unidade_administradora_cidade_codigo_ibge")]
    [InlineData("unidade_administradora_cidade_nome")]
    [InlineData("unidade_administradora_cidade_uf")]
    public void Cidade_AceitaNulo(string coluna) =>
        ModeloDaSelecao.Colunas(Tabela).Single(c => c.Nome == coluna).Anulavel.Should().BeTrue();

    [Fact(DisplayName = "O nome do processo cabe nos 300 caracteres que a divulgação pública também respeita")]
    public void Nome_TemALarguraDoLimite() =>
        ModeloDaSelecao.Colunas(Tabela).Single(static c => c.Nome == "nome").LarguraMaxima.Should().Be(LarguraDoNome);

    [Fact(DisplayName = "A tabela guarda a identidade numa coluna só por campo, sem repetir o prefixo da raiz")]
    public void Tabela_NaoTemColunaComPrefixoDaIdentidade() =>
        ModeloDaSelecao.Colunas(Tabela).Select(static c => c.Nome)
            .Should().NotContain(static nome => nome.StartsWith("identidade_", StringComparison.Ordinal));
}
