namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Globalization;
using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class LimiteDeConsultaDeContaNoModeloTests
{
    private const string Tabela = "limites_de_consulta_de_conta";

    [Fact]
    public void Modelo_TabelaDoLimite_TemComentarioNaTabelaEEmTodasAsColunas()
    {
        ModeloDaSelecao.ComentarioDaTabela(typeof(LimiteDeConsultaDeContaRecord)).Should().NotBeNullOrWhiteSpace();
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(Tabela);

        colunas.Select(c => c.Nome).Should().BeEquivalentTo("resumo_da_conta", "quantidade", "quantidade_permitida", "inicio_do_periodo", "vence_em");
        colunas.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.Comentario) && !c.Anulavel);
    }

    [Fact]
    public void Modelo_TabelaDoLimite_GuardaSoOResumoDaContaDeQuemConsulta()
    {
        ModeloDaSelecao.Entidade(typeof(LimiteDeConsultaDeContaRecord)).FindPrimaryKey()!.Properties.Select(p => p.Name)
            .Should().Equal(nameof(LimiteDeConsultaDeContaRecord.ResumoDaConta));
        ModeloDaSelecao.Colunas(Tabela).Single(c => c.Nome == "resumo_da_conta").LarguraMaxima.Should().Be(64);
    }

    [Fact]
    public void Modelo_TabelaDoLimite_TemNomesExplicitosDentroDoLimiteDoBanco()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, "ix_limites_de_consulta_de_conta_vence_em");
        indice.Colunas.Should().Equal("vence_em");
        indice.Unico.Should().BeFalse();

        string[] nomes =
        [
            "ix_limites_de_consulta_de_conta_vence_em",
            "ck_limites_de_consulta_de_conta_quantidade",
            "ck_limites_de_consulta_de_conta_periodo",
            "pk_limites_de_consulta_de_conta",
        ];
        nomes.Should().OnlyContain(n => Encoding.UTF8.GetByteCount(n) <= 63);
        ModeloDaSelecao.SqlDaRestricao(typeof(LimiteDeConsultaDeContaRecord), "ck_limites_de_consulta_de_conta_quantidade").Should().Contain("quantidade > 0");
    }

    [Fact]
    public void Modelo_TabelaDoLimite_ExigeQuantidadePermitidaMaiorQueZero()
    {
        const string Nome = "ck_limites_de_consulta_de_conta_permitida";

        Encoding.UTF8.GetByteCount(Nome).Should().BeLessThanOrEqualTo(63);
        ModeloDaSelecao.SqlDaRestricao(typeof(LimiteDeConsultaDeContaRecord), Nome).Should().Contain("quantidade_permitida > 0");
    }

    [Fact]
    public void Resumo_MesmoEmissorEConta_EhSempreOMesmoEDiferenteEntreContas()
    {
        string resumo = LimiteDeConsultasDeContaNoPostgres.ResumoDa("https://idp.exemplo/realms/x", "conta-a");

        resumo.Should().MatchRegex("^[0-9a-f]{64}$").And.NotContain("conta-a");
        LimiteDeConsultasDeContaNoPostgres.ResumoDa("https://idp.exemplo/realms/x", "conta-a").Should().Be(resumo);
        LimiteDeConsultasDeContaNoPostgres.ResumoDa("https://idp.exemplo/realms/x", "conta-b").Should().NotBe(resumo);
        LimiteDeConsultasDeContaNoPostgres.ResumoDa("https://idp.exemplo/realms/y", "conta-a").Should().NotBe(resumo);
    }

    [Theory]
    [InlineData(1, "00:00:01")]
    [InlineData(60, "01:00:00")]
    [InlineData(60, "1.00:00:00")]
    [InlineData(1_000_000, "01:00:00")]
    public void Opcoes_ComQuantidadeEDuracaoValidas_Passa(int quantidade, string duracao) =>
        Validar(quantidade, TimeSpan.Parse(duracao, CultureInfo.InvariantCulture)).Succeeded.Should().BeTrue();

    [Theory]
    [InlineData(0, "01:00:00")]
    [InlineData(-1, "01:00:00")]
    [InlineData(1_000_001, "01:00:00")]
    [InlineData(int.MaxValue, "01:00:00")]
    [InlineData(60, "00:00:00")]
    [InlineData(60, "-01:00:00")]
    [InlineData(60, "1.00:00:01")]
    public void Opcoes_ComUmDosValoresInvalido_FalhaNaSubida(int quantidade, string duracao) =>
        Validar(quantidade, TimeSpan.Parse(duracao, CultureInfo.InvariantCulture)).Failed.Should().BeTrue();

    [Fact]
    public void Opcoes_SemNenhumValorConfigurado_FalhaNaSubidaComAsDuasFalhas()
    {
        ValidateOptionsResult resultado = new LimiteDeConsultasDeContaOptionsValidator().Validate(null, new LimiteDeConsultasDeContaOptions());

        resultado.Failures.Should().HaveCount(2);
    }

    [Fact]
    public void Opcoes_QuantidadeEDuracaoInvalidas_InformaAsDuasFalhasDeUmaVez()
    {
        ValidateOptionsResult resultado = Validar(0, TimeSpan.FromDays(3));

        resultado.Failures.Should().HaveCount(2);
    }

    private static ValidateOptionsResult Validar(int quantidade, TimeSpan duracao) =>
        new LimiteDeConsultasDeContaOptionsValidator().Validate(null, new LimiteDeConsultasDeContaOptions { Quantidade = quantidade, Duracao = duracao });
}
