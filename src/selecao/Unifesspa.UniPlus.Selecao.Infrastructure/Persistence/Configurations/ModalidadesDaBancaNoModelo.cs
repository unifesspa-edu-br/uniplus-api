namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O mapeamento das modalidades da convocação que uma banca atende, igual para a banca da fase e para a da etapa: a marca de
/// declaração na tabela da banca e uma tabela filha, chaveada pelo código dentro da banca. A origem copiada não tem chave
/// estrangeira, porque o cadastro é de outro esquema; a unicidade da origem dentro da banca é restrição adiada, criada por script.
/// </summary>
internal static class ModalidadesDaBancaNoModelo
{
    internal const string UuidVazio = "00000000-0000-0000-0000-000000000000";

    /// <param name="banca">O mapeamento da banca.</param>
    /// <param name="filtroDeclarado">A marca de que a banca declarou as modalidades.</param>
    /// <param name="modalidades">A coleção das modalidades copiadas.</param>
    /// <param name="tabela">A tabela filha das modalidades.</param>
    /// <param name="donoId">A propriedade de sombra com o identificador da banca.</param>
    internal static void Configurar<TBanca>(
        EntityTypeBuilder<TBanca> banca,
        Expression<Func<TBanca, bool>> filtroDeclarado,
        Expression<Func<TBanca, IEnumerable<ModalidadeDaConvocacaoCopiada>?>> modalidades,
        string tabela,
        string donoId)
        where TBanca : class
    {
        ArgumentNullException.ThrowIfNull(banca);

        banca.Property(filtroDeclarado).HasComment("Indica se a banca declarou as modalidades da convocação que atende; sem declaração, atende todas, e declarada sem modalidades não atende nenhuma.");
        banca.OwnsMany(modalidades, modalidade => ConfigurarTabela(modalidade, tabela, donoId));
        banca.Navigation(modalidades).HasField("_modalidadesDaConvocacao").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarTabela<TBanca>(OwnedNavigationBuilder<TBanca, ModalidadeDaConvocacaoCopiada> modalidade, string tabela, string donoId)
        where TBanca : class
    {
        modalidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        modalidade.ToTable(tabela, restricoes =>
        {
            restricoes.HasComment("Modalidades da convocação que a banca atende, copiadas do cadastro com o identificador de origem.");
            restricoes.HasCheckConstraint($"ck_{tabela}_origem_id", $"modalidade_origem_id <> '{UuidVazio}'");
            restricoes.HasCheckConstraint($"ck_{tabela}_posicao", "posicao >= 1");
        });
        modalidade.WithOwner().HasForeignKey(donoId).HasConstraintName($"fk_{tabela}_banca");
        modalidade.Property<Guid>(donoId).HasComment("Identificador da banca que atende a modalidade.");
        modalidade.HasKey(donoId, nameof(ModalidadeDaConvocacaoCopiada.Codigo)).HasName($"pk_{tabela}");
        modalidade.Property(m => m.Codigo).HasColumnName("modalidade_codigo").HasMaxLength(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo).IsRequired()
            .HasComment("Código da modalidade da convocação copiado do cadastro.");
        modalidade.Property(m => m.OrigemId).HasColumnName("modalidade_origem_id").IsRequired()
            .HasComment("Modalidade da convocação, no cadastro de onde ela vem; não se repete na mesma banca.");
        modalidade.Property(m => m.Posicao).HasColumnName("posicao").HasComment("Ordem da modalidade na lista da banca, começando em 1.");
        modalidade.HasIndex(m => m.OrigemId).HasDatabaseName($"ix_{tabela}_origem");
    }
}
