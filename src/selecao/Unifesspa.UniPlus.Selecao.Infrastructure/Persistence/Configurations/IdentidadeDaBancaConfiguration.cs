namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

public sealed class IdentidadeDaBancaConfiguration : IEntityTypeConfiguration<IdentidadeDaBanca>
{
    public void Configure(EntityTypeBuilder<IdentidadeDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarIdentidade(builder);
        ConfigurarOrigem(builder);
        ModalidadesDaBancaNoModelo.Configurar(builder, b => b.FiltroDeModalidadesDeclarado, b => b.ModalidadesDaConvocacao, "modalidades_da_banca", "BancaId");
        ItensDeConferenciaNoModelo.Configurar(builder, b => b.ItensDeConferencia, "itens_de_conferencia_da_banca", "BancaId");
    }

    private static void ConfigurarIdentidade(EntityTypeBuilder<IdentidadeDaBanca> builder)
    {
        builder.ToTable("bancas", tabela =>
        {
            tabela.HasComment("Identifica as bancas do processo seletivo, declaradas numa fase ou numa etapa do edital ou cadastradas pela unidade ao lado de uma declarada.");
            tabela.HasCheckConstraint("ck_bancas_lugar", $"lugar IN ({SqlDosCodigosDeContrato.Lista<LugarDaBanca>()})");
            tabela.HasCheckConstraint("ck_bancas_retirada_na_versao", "retirada_na_versao IS NULL OR retirada_na_versao > 0");
            tabela.HasCheckConstraint("ck_bancas_banca_de_origem", "banca_de_origem_id <> id");
        });
        builder.HasKey(b => b.Id).HasName("pk_bancas");
        builder.Property(b => b.Id).ValueGeneratedNever().HasComment("Identifica a banca no processo seletivo.");
        builder.Property(b => b.ProcessoSeletivoId).HasComment("Processo seletivo ao qual a banca pertence.");
        builder.Property(b => b.RetiradaNaVersao).HasColumnName("retirada_na_versao")
            .HasComment("Número da versão em que a banca foi retirada da configuração.");
        builder.Property(b => b.Chave).HasConversion<ChaveLocalValueConverter>()
            .HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired()
            .HasComment("Código da banca dentro do processo seletivo, escrito por quem configura.");
        builder.Property(b => b.Lugar).HasMaxLength(LugarDaBancaConfiguration.ComprimentoMaximo()).IsRequired()
            .HasComment(LugarDaBancaConfiguration.Descricao);
        builder.HasIndex(b => new { b.ProcessoSeletivoId, b.Chave }).IsUnique()
            .HasDatabaseName("ux_bancas_processo_chave_local");
        builder.HasAlternateKey(b => new { b.Id, b.ProcessoSeletivoId, b.Lugar }).HasName("uq_bancas_id_processo_lugar");
        builder.HasAlternateKey(b => new { b.Id, b.ProcessoSeletivoId }).HasName("uq_bancas_id_processo");
    }

    // A chave composta impede que a banca cadastrada tenha origem em outro processo ou em outro lugar.
    private static void ConfigurarOrigem(EntityTypeBuilder<IdentidadeDaBanca> builder)
    {
        builder.Property(b => b.BancaDeOrigemId)
            .HasComment("Banca do edital ao lado da qual a unidade cadastrou esta, vazia na banca que o próprio edital declara.");
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(b => new { b.BancaDeOrigemId, b.ProcessoSeletivoId, b.Lugar })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId, b.Lugar })
            .HasConstraintName("fk_bancas_banca_de_origem").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.BancaDeOrigemId, b.ProcessoSeletivoId, b.Lugar }).HasDatabaseName("ix_bancas_banca_de_origem");
    }
}
