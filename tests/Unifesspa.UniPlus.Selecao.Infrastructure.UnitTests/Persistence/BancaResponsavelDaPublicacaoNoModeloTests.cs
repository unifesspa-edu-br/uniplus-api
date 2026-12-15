namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class BancaResponsavelDaPublicacaoNoModeloTests
{
    [Theory]
    [InlineData(typeof(ProdutoDaFase), "publicacoes_previstas_da_fase", "fase")]
    [InlineData(typeof(ProdutoDaEtapa), "publicacoes_previstas_da_etapa", "etapa")]
    public void BancaResponsavel_NoModelo_TemColunaAnulavelChaveEstrangeiraIndiceERestricao(Type tipo, string tabela, string lugar)
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(tipo);

        ColunaDoModelo coluna = ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "banca_responsavel_id");
        coluna.Anulavel.Should().BeTrue();

        IForeignKey fk = entidade.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(IdentidadeDaBanca));
        fk.Properties.Select(p => p.Name).Should().Equal("BancaResponsavelId");
        fk.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
        fk.GetConstraintName().Should().Be($"fk_publicacoes_previstas_da_{lugar}_banca");

        ModeloDaSelecao.Indice(tabela, $"ix_publicacoes_previstas_da_{lugar}_banca_responsavel").Colunas.Should().Equal("banca_responsavel_id");

        ICheckConstraint restricao = entidade.GetCheckConstraints().Single(c => c.Name == $"ck_publicacoes_previstas_da_{lugar}_banca_resolvida");
        restricao.Sql.Should().Be("banca_responsavel_id IS NULL OR banca_responsavel_chave IS NOT NULL");
    }
}
