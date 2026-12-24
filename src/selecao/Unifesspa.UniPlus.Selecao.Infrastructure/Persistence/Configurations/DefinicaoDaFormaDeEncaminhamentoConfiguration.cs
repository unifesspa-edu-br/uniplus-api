namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class DefinicaoDaFormaDeEncaminhamentoConfiguration : IEntityTypeConfiguration<DefinicaoDaFormaDeEncaminhamento>
{
    public void Configure(EntityTypeBuilder<DefinicaoDaFormaDeEncaminhamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculoEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DefinicaoDaFormaDeEncaminhamento> builder)
    {
        string codigos = SqlDosCodigosDeContrato.Lista<FormaDeEncaminhamento>();
        builder.ToTable("formas_de_encaminhamento", tabela =>
        {
            tabela.HasComment("Definições, pela unidade, de como as pessoas de uma análise são distribuídas entre as bancas; vale a de maior número, e nenhuma é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_formas_de_encaminhamento_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_formas_de_encaminhamento_primeira", "(numero = 1) = (forma_anterior IS NULL)");
            tabela.HasCheckConstraint("ck_formas_de_encaminhamento_mudanca", "forma_anterior <> forma");
            tabela.HasCheckConstraint("ck_formas_de_encaminhamento_forma", $"forma IN ({codigos})");
            tabela.HasCheckConstraint("ck_formas_de_encaminhamento_forma_anterior", $"forma_anterior IN ({codigos})");
        });
        builder.HasKey(definicao => definicao.Id);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<DefinicaoDaFormaDeEncaminhamento> builder)
    {
        builder.Property(definicao => definicao.Id).ValueGeneratedNever().HasComment("Identificador da definição.");
        builder.Property(definicao => definicao.ProcessoSeletivoId).HasComment("Processo seletivo a que a análise pertence.");
        builder.Property(definicao => definicao.BancaId).HasComment("Primeira banca que o edital declara para a análise, que a identifica.");
        builder.Property(definicao => definicao.Numero).HasComment("Ordem da definição entre as da mesma análise, a partir de 1.");
        builder.Property(definicao => definicao.FormaAnterior)
            .HasComment("Forma fixada pela definição anterior, vazia na primeira, quando valia a manual por falta de definição.");
        builder.Property(definicao => definicao.Forma).HasComment("Forma definida para distribuir as pessoas entre as bancas.");
        builder.Property(definicao => definicao.DefinidaEm).HasColumnType("timestamp with time zone").HasComment("Data e hora da definição.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DefinicaoDaFormaDeEncaminhamento> builder)
    {
        builder.Property(definicao => definicao.DefinidaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).IsRequired()
            .HasComment("Emissor da conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255).IsRequired()
            .HasComment("Conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(255)
            .HasComment("Nome de quem definiu, no momento da definição, quando informado.");
    }

    private static void ConfigurarVinculoEIndices(EntityTypeBuilder<DefinicaoDaFormaDeEncaminhamento> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_formas_de_encaminhamento_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.Numero }).IsUnique()
            .HasDatabaseName("ux_formas_de_encaminhamento_banca_numero");
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId })
            .HasDatabaseName("ix_formas_de_encaminhamento_banca_processo");
    }
}
