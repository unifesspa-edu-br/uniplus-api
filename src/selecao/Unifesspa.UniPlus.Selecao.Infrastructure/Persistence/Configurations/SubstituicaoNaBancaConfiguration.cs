namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoNaBancaConfiguration : IEntityTypeConfiguration<SubstituicaoNaBanca>
{
    public void Configure(EntityTypeBuilder<SubstituicaoNaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarRelacoesEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<SubstituicaoNaBanca> builder)
    {
        builder.ToTable("substituicoes_na_banca", tabela =>
        {
            tabela.HasComment("Períodos de substituição de integrantes da banca.");
            tabela.HasCheckConstraint("ck_substituicoes_na_banca_motivo_cifra", RestricaoDoTextoCifrado.Tamanho("motivo_cifrado"));
            tabela.HasCheckConstraint("ck_substituicoes_na_banca_periodo", "encerrada_em >= iniciada_em");
            tabela.HasCheckConstraint("ck_substituicoes_na_banca_designacoes", "designacao_substituida_id <> designacao_substituta_id");
        });
    }

    private static void ConfigurarColunas(EntityTypeBuilder<SubstituicaoNaBanca> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Ignore(item => item.Periodo);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identificador da substituição.");
        builder.Property(item => item.BancaId).HasComment("Identificador da banca.");
        builder.Property(item => item.DesignacaoSubstituidaId).HasComment("Designação substituída.");
        builder.Property(item => item.DesignacaoSubstitutaId).HasComment("Designação substituta.");
        builder.Property(item => item.IniciadaEm).HasComment("Início da substituição.");
        builder.Property(item => item.EncerradaEm).HasComment("Fim da substituição.");
        builder.Property(item => item.RegistradaEm).IsRequired().HasComment("Instante do registro da substituição, informado pelo sistema no momento do ato. O vice só exerce a presidência a partir do maior entre este instante e o início da substituição.");
        builder.Property(item => item.MotivoCifrado).HasField("_motivoCifrado").UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasColumnType("bytea")
            .HasComment("Motivo da substituição, guardado com proteção criptográfica; só o sistema o lê.");
        builder.Property(item => item.RegistradaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Emissor da conta de quem registrou.");
        builder.Property(item => item.RegistradaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Conta de quem registrou.");
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarRelacoesEIndices(EntityTypeBuilder<SubstituicaoNaBanca> builder)
    {
        builder.ConfigurarRelacaoComIdentidadeDaBanca("fk_substituicoes_na_banca_banca");
        builder.HasIndex(item => item.BancaId).HasDatabaseName("ix_substituicoes_na_banca_banca");
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(item => new { item.DesignacaoSubstituidaId, item.BancaId })
            .HasPrincipalKey(item => new { item.Id, item.BancaId }).HasConstraintName("fk_substituicoes_na_banca_designacao_substituida").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(item => new { item.DesignacaoSubstitutaId, item.BancaId })
            .HasPrincipalKey(item => new { item.Id, item.BancaId }).HasConstraintName("fk_substituicoes_na_banca_designacao_substituta").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.DesignacaoSubstitutaId, item.IniciadaEm, item.EncerradaEm })
            .HasDatabaseName("ix_substituicoes_na_banca_substituta");
    }
}
