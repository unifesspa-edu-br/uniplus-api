namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>
/// As colunas obrigatórias que guardam cifrado o resultado de um registro do julgamento. O repositório cifra e decifra; o EF
/// só vê o conteúdo cifrado.
/// </summary>
internal static class ResultadoCifradoNoModelo
{
    internal static void Configurar<TRegistro>(EntityTypeBuilder<TRegistro> builder,
        Expression<Func<TRegistro, byte[]?>> cifrado, Expression<Func<TRegistro, byte[]?>> hmac, string comentario)
        where TRegistro : class
    {
        builder.Property(cifrado).HasColumnName("resultado_cifrado").HasColumnType("bytea").IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment(comentario);
        builder.Property(hmac).HasColumnName("resultado_hmac").HasColumnType("bytea").IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("HMAC que prende o conteúdo cifrado a este registro.");
    }
}
