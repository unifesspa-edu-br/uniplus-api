namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class TermoESubstituicaoNaBancaNoModeloTests
{
    [Fact]
    public void Modelo_DoTermo_MapeiaSituacaoEConcorrencia()
    {
        ModeloDaSelecao.Colunas("termos_assinados_da_banca").Select(coluna => coluna.Nome)
            .Should().Contain(["portaria_id", "situacao", "hash_sha256", "xmin"]);
        ModeloDaSelecao.Propriedade(typeof(TermoAssinadoDaBanca), "Version").IsConcurrencyToken.Should().BeTrue();
    }

    [Fact]
    public void Modelo_DoTermo_VinculaPortariaDoMesmoProcesso()
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(typeof(TermoAssinadoDaBanca)).GetForeignKeys().Should().ContainSingle().Subject;
        chave.GetConstraintName().Should().Be("fk_termos_assinados_da_banca_portaria");
        chave.Properties.Select(item => item.GetColumnName()).Should().Equal("portaria_id", "processo_seletivo_id");
        chave.PrincipalKey.Properties.Select(item => item.GetColumnName()).Should().Equal("id", "processo_seletivo_id");
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Theory]
    [InlineData("fk_substituicoes_na_banca_designacao_substituida", "designacao_substituida_id")]
    [InlineData("fk_substituicoes_na_banca_designacao_substituta", "designacao_substituta_id")]
    public void Modelo_DaSubstituicao_VinculaDesignacaoDaMesmaBanca(string nome, string coluna)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(typeof(SubstituicaoNaBanca)).GetForeignKeys()
            .Single(item => item.GetConstraintName() == nome);
        chave.Properties.Select(item => item.GetColumnName()).Should().Equal(coluna, "banca_id");
        chave.PrincipalEntityType.GetTableName().Should().Be("designacoes_na_banca");
        chave.PrincipalKey.Properties.Select(item => item.GetColumnName()).Should().Equal("id", "banca_id");
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void Modelo_DaSubstituicao_UsaConcorrenciaOtimista() =>
        ModeloDaSelecao.Propriedade(typeof(SubstituicaoNaBanca), "Version").IsConcurrencyToken.Should().BeTrue();

    [Fact]
    public void Modelo_DaSubstituicao_AdmitePeriodoVazio() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(SubstituicaoNaBanca), "ck_substituicoes_na_banca_periodo")
            .Should().Be("encerrada_em >= iniciada_em");

    [Fact]
    public void Modelo_DoMotivoCifrado_ExigeBytesEClassificaComoSensivel()
    {
        IProperty propriedade = ModeloDaSelecao.Propriedade(typeof(SubstituicaoNaBanca), "MotivoCifrado");
        propriedade.GetColumnName().Should().Be("motivo_cifrado");
        propriedade.GetColumnType().Should().Be("bytea");
        propriedade.IsNullable.Should().BeFalse();
        propriedade.GetComment().Should().NotBeNullOrWhiteSpace();
        ClassificacaoDeProtecaoNoModelo.Resolver(propriedade).Should().Be(ClassificacaoDeProtecao.Sensivel);
        ModeloDaSelecao.SqlDaRestricao(typeof(SubstituicaoNaBanca), "ck_substituicoes_na_banca_motivo_cifra")
            .Should().Be("octet_length(motivo_cifrado) > 0 AND octet_length(motivo_cifrado) <= 2800");
    }
    [Fact]
    public void Modelo_DoRegistroDaSubstituicao_UsaTipoEClassificacaoDoInicio()
    {
        IProperty registro = ModeloDaSelecao.Propriedade(typeof(SubstituicaoNaBanca), "RegistradaEm");
        IProperty inicio = ModeloDaSelecao.Propriedade(typeof(SubstituicaoNaBanca), "IniciadaEm");
        registro.GetColumnName().Should().Be("registrada_em");
        registro.GetColumnType().Should().Be(inicio.GetColumnType()).And.Be("timestamp with time zone");
        registro.IsNullable.Should().BeFalse();
        registro.GetComment().Should().NotBeNullOrWhiteSpace();
        ClassificacaoDeProtecaoNoModelo.Resolver(registro).Should().Be(ClassificacaoDeProtecaoNoModelo.Resolver(inicio));
    }

}
