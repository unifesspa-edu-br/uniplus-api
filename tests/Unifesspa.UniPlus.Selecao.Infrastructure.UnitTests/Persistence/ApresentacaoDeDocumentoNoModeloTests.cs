namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ApresentacaoDeDocumentoNoModeloTests
{
    [Fact]
    public void Pessoa_ChaveComposta_NaoApagaEmCascata()
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(typeof(ApresentacaoDeDocumento)).GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == typeof(OcorrenciaDeGrupoDaInscricaoRecord));
        chave.GetConstraintName().Should().Be("fk_apresentacoes_de_documento_grupos_da_inscricao");
        chave.Properties.Select(p => p.Name).Should().Equal("InscricaoId", "GrupoCodigo", "MembroId");
        chave.PrincipalKey.GetName().Should().Be("ux_grupos_da_inscricao_membro");
        chave.DeleteBehavior.Should().Be(DeleteBehavior.ClientNoAction);
    }

    [Fact]
    public void Pessoa_GrupoEMembro_SaoAmbosNulosOuPreenchidos() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ApresentacaoDeDocumento), "ck_apresentacoes_de_documento_pessoa_completa")
            .Should().Be("num_nulls(grupo_codigo, membro_id) IN (0, 2)");

    [Fact]
    public void DocumentoVigente_IndiceUnico_ConsideraNulosIguais()
    {
        IIndex indice = ModeloDaSelecao.Entidade(typeof(ApresentacaoDeDocumento)).GetIndexes()
            .Single(i => i.GetDatabaseName() == "ux_apresentacoes_de_documento_vigente");
        indice.IsUnique.Should().BeTrue();
        indice.GetAreNullsDistinct().Should().BeFalse();
        indice.Properties.Select(p => p.Name).Should().Equal("InscricaoId", "RecursoId", "ExigenciaId", "GrupoCodigo", "MembroId");
    }

    [Fact]
    public void Modelo_ColunaEIndiceAntigos_NaoExistem()
    {
        ModeloDaSelecao.Colunas("apresentacoes_de_documento").Should().NotContain(c => c.Nome == "ocorrencia_id");
        ModeloDaSelecao.Entidade(typeof(ApresentacaoDeDocumento)).GetIndexes()
            .Should().NotContain(i => i.GetDatabaseName() == "ix_apresentacoes_de_documento_inscricao_exigencia");
    }
}
