namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// As colunas que guardam cifrado o resultado de um registro do julgamento. O repositório cifra e decifra; o EF só vê o
/// conteúdo cifrado.
/// </summary>
internal static class ResultadoCifradoNoModelo
{
    /// <summary>O conteúdo cifrado e o HMAC que o prende ao registro existem juntos ou não existem.</summary>
    internal const string ConteudoComHmac = "num_nonnulls(resultado_cifrado, resultado_hmac) IN (0, 2)";

    internal static void Configurar<TRegistro>(EntityTypeBuilder<TRegistro> builder,
        Expression<Func<TRegistro, byte[]?>> cifrado, Expression<Func<TRegistro, byte[]?>> hmac, string comentario)
        where TRegistro : class
    {
        builder.Property(cifrado).HasColumnName("resultado_cifrado").HasColumnType("bytea")
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment(comentario);
        builder.Property(hmac).HasColumnName("resultado_hmac").HasColumnType("bytea")
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("HMAC que prende o conteúdo cifrado a este registro.");
    }
}
