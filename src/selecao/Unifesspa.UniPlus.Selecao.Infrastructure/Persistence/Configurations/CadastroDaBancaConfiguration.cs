namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CadastroDaBancaConfiguration : IEntityTypeConfiguration<CadastroDaBanca>
{
    public void Configure(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarEncerramento(builder);
        ConfigurarBanca(builder);
        ConfigurarFilhos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        builder.ToTable("cadastros_das_bancas", static tabela =>
        {
            tabela.HasComment("O que a unidade mantém de cada banca sem retificar o edital; a linha não é apagada, e o encerramento gravado não muda.");
            tabela.HasCheckConstraint("ck_cadastros_das_bancas_nome", "btrim(nome) <> ''");
            tabela.HasCheckConstraint("ck_cadastros_das_bancas_sem_nome", "nome IS NOT NULL OR (cadastrada_em IS NULL AND encerrada_em IS NOT NULL)");
            tabela.HasCheckConstraint("ck_cadastros_das_bancas_encerramento", "num_nonnulls(encerrada_em, encerrada_por_emissor, encerrada_por_conta_id) IN (0, 3)");
        });
        builder.HasKey(cadastro => cadastro.Id);
        // Concorrência otimista pela coluna de sistema xmin (ADR-0119).
        builder.Property<uint>("Version").IsRowVersion();
    }

    private static void ConfigurarColunas(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        builder.Property(cadastro => cadastro.Id).ValueGeneratedNever().HasComment("Identificador da banca a que o cadastro pertence.");
        builder.Property(cadastro => cadastro.ProcessoSeletivoId).HasComment("Processo seletivo da banca.");
        builder.Property(cadastro => cadastro.Nome).HasMaxLength(CadastroDaBanca.MaximoDeCaracteresDoNome)
            .HasComment("Nome da banca, vazio só na banca do edital encerrada sem ter recebido nome.");
        builder.Property(cadastro => cadastro.Local).HasMaxLength(CadastroDaBanca.MaximoDeCaracteresDoLocal)
            .HasComment("Lugar em que a banca trabalha, quando informado.");
        builder.Property(cadastro => cadastro.CadastradaEm).HasComment("Data e hora em que a unidade cadastrou a banca, vazia na banca que o edital declara.");
    }

    private static void ConfigurarEncerramento(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        builder.Property(cadastro => cadastro.EncerradaEm).HasComment("Data e hora do encerramento da banca, vazia enquanto ela não é encerrada.");
        builder.Property(cadastro => cadastro.EncerradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Emissor da conta de quem encerrou a banca.");
        builder.Property(cadastro => cadastro.EncerradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem encerrou a banca.");
    }

    private static void ConfigurarBanca(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(cadastro => new { cadastro.Id, cadastro.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_cadastros_das_bancas_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(cadastro => new { cadastro.Id, cadastro.ProcessoSeletivoId }).HasDatabaseName("ix_cadastros_das_bancas_banca_processo");
        builder.HasIndex(cadastro => cadastro.ProcessoSeletivoId).HasDatabaseName("ix_cadastros_das_bancas_processo");
    }

    private static void ConfigurarFilhos(EntityTypeBuilder<CadastroDaBanca> builder)
    {
        builder.HasMany(cadastro => cadastro.PeriodosDeTrabalho).WithOne().HasForeignKey(periodo => periodo.BancaId)
            .HasConstraintName("fk_periodos_de_trabalho_da_banca_cadastro").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(cadastro => cadastro.Alteracoes).WithOne().HasForeignKey(alteracao => alteracao.BancaId)
            .HasConstraintName("fk_alteracoes_da_banca_cadastro").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(cadastro => cadastro.PeriodosDeTrabalho).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(cadastro => cadastro.Alteracoes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
