namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class RelacaoComIdentidadeDaBanca
{
    public static void ConfigurarRelacaoComIdentidadeDaBanca<TEntity>(this EntityTypeBuilder<TEntity> builder, string nomeDaRestricao)
        where TEntity : class
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey("BancaId")
            .HasConstraintName(nomeDaRestricao).OnDelete(DeleteBehavior.Restrict);
    }
}
