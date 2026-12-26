namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O repositório cifra o conteúdo antes de gravar e o decifra depois de ler; o EF só vê o conteúdo cifrado.</summary>
internal sealed class VersaoDoRecursoConfiguration : IEntityTypeConfiguration<VersaoDoRecurso>
{
    public void Configure(EntityTypeBuilder<VersaoDoRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("versoes_do_recurso", static tabela =>
        {
            tabela.HasComment("Versão de um recurso, com o conteúdo completo daquele envio. É também o comprovante; nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_versoes_do_recurso_numero", "numero >= 1");
        });
        ConfigurarIdentidade(builder);
        ConfigurarConteudo(builder);
    }

    private static void ConfigurarIdentidade(EntityTypeBuilder<VersaoDoRecurso> builder)
    {
        builder.HasKey(versao => versao.Id);
        builder.Property(versao => versao.Id).ValueGeneratedNever().HasComment("Identificador da versão.");
        builder.Property(versao => versao.RecursoId).HasComment("Recurso a que a versão pertence.");
        builder.Property(versao => versao.Numero).HasComment("Posição da versão no recurso, a partir de 1; vale a de maior número.");
        builder.Property(versao => versao.ApresentadaEm).HasComment("Instante em que a versão foi enviada.");
        builder.HasIndex(versao => new { versao.RecursoId, versao.Numero }).IsUnique()
            .HasDatabaseName(IRecursosApresentados.ChaveDoNumeroDaVersao);
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<VersaoDoRecurso> builder)
    {
        builder.Ignore(versao => versao.Conteudo);
        builder.Ignore(versao => versao.ETag);
        builder.Property(versao => versao.HashIntegridade).HasMaxLength(64).IsFixedLength().IsRequired()
            .HasComment("SHA-256 do que identifica a versão, mostrado no comprovante como código de verificação.");
        builder.Property(versao => versao.ConteudoCifrado).HasColumnType("bytea").IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("Respostas, aceites e relação dos documentos da versão, guardados cifrados.");
        builder.Property(versao => versao.ConteudoHmac).HasColumnType("bytea").IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment("HMAC que prende o conteúdo cifrado a esta versão.");
    }
}
