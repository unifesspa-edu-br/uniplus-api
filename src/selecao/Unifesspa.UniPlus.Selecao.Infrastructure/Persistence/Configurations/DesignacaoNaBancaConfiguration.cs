namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DesignacaoNaBancaConfiguration : IEntityTypeConfiguration<DesignacaoNaBanca>
{
    public void Configure(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarPropriedades(builder);
        ConfigurarPessoa(builder);
        ConfigurarRelacionamentos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.ToTable("designacoes_na_banca", tabela =>
        {
            tabela.HasComment("Pessoas designadas a uma banca, incluindo a composição em montagem e as revogações.");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_titularidade", $"titularidade IN ({SqlDosCodigosDeContrato.Lista<TitularidadeNaBanca>()})");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_funcao", $"funcao_na_banca IN ({SqlDosCodigosDeContrato.Lista<FuncaoNaBanca>()})");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_funcao_titular", "funcao_na_banca = 'INTEGRANTE' OR titularidade = 'TITULAR'");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_vigencia", "vigente_ate IS NULL OR vigente_ate > vigente_de");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_ato", "num_nonnulls(designada_em, designada_por_emissor, designada_por_conta_id, versao_configuracao_id) IN (0, 4)");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_portaria", "designada_em IS NULL OR portaria_id IS NOT NULL");
            tabela.HasCheckConstraint("ck_designacoes_na_banca_revogacao", "num_nonnulls(revogada_em, revogada_por_emissor, revogada_por_conta_id) IN (0, 3) AND (revogada_em IS NULL OR (designada_em IS NOT NULL AND revogada_em >= designada_em))");
        });
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever().HasComment("Identifica o registro de uma pessoa na composição da banca.");
        builder.Property(item => item.BancaId).HasComment("Banca para a qual a pessoa foi designada.");
        builder.Property(item => item.PortariaId).HasComment("Portaria que fundamenta a designação.");
        builder.Property(item => item.Titularidade).HasMaxLength(20).HasComment("Indica se a pessoa participa como titular ou suplente.");
        builder.Property(item => item.FuncaoNaBanca).HasMaxLength(20).HasComment("Indica a atribuição da pessoa na composição da banca.");
        builder.Property(item => item.VigenteDe).HasComment("Início do período de atuação da pessoa na banca; vale só depois do registro da designação.");
        builder.Property(item => item.VigenteAte).HasComment("Fim da vigência da designação, quando definido.");
        ConfigurarInstantes(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarInstantes(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.Property(item => item.DesignadaEm).HasComment("Data e hora do ato de designação.");
        builder.Property(item => item.VersaoConfiguracaoId).HasComment("Versão da configuração que governou o ato.");
        builder.Property(item => item.RevogadaEm).HasComment("Momento em que a designação foi revogada, quando houver.");
        builder.Property(item => item.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(item => item.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.Property(item => item.DesignadaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).HasComment("Emissor da conta de quem designou.");
        builder.Property(item => item.DesignadaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).HasComment("Conta de quem designou.");
        builder.Property(item => item.RevogadaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).HasComment("Emissor da conta de quem revogou.");
        builder.Property(item => item.RevogadaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).HasComment("Conta de quem revogou.");
    }

    private static void ConfigurarPessoa(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.OwnsOne(item => item.Pessoa, pessoa =>
        {
            pessoa.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            pessoa.Property(item => item.Emissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_emissor").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta da pessoa designada.");
            pessoa.Property(item => item.ContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_conta_id").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta da pessoa designada.");
            pessoa.Property(item => item.Nome).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_nome").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome da pessoa designada no momento do registro.");
        });
        builder.Navigation(item => item.Pessoa).IsRequired();
    }

    private static void ConfigurarRelacionamentos(EntityTypeBuilder<DesignacaoNaBanca> builder)
    {
        builder.ConfigurarRelacaoComIdentidadeDaBanca("fk_designacoes_na_banca_banca");
        builder.HasOne<PortariaDeDesignacao>().WithMany().HasForeignKey(item => item.PortariaId)
            .HasConstraintName("fk_designacoes_na_banca_portaria").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(item => item.VersaoConfiguracaoId)
            .HasConstraintName("fk_designacoes_na_banca_versao_configuracao").OnDelete(DeleteBehavior.Restrict);
        builder.HasAlternateKey(item => new { item.Id, item.BancaId }).HasName("ux_designacoes_na_banca_id_banca");
        builder.HasIndex(item => item.BancaId).HasDatabaseName("ix_designacoes_na_banca_banca");
        builder.HasIndex(item => item.PortariaId).HasDatabaseName("ix_designacoes_na_banca_portaria");
        builder.HasIndex(item => item.VersaoConfiguracaoId, "ix_designacoes_na_banca_versao_configuracao_id").HasDatabaseName("ix_designacoes_na_banca_versao_configuracao_id");
    }
}
