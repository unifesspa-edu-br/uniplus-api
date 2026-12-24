namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDaDuracaoDaEntrevistaConfiguration : IEntityTypeConfiguration<DefinicaoDaDuracaoDaEntrevista>
{
    public void Configure(EntityTypeBuilder<DefinicaoDaDuracaoDaEntrevista> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("duracoes_da_entrevista", static tabela =>
        {
            tabela.HasComment("Definições, pela unidade, de quanto dura cada entrevista de uma análise; vale a de maior número, e nenhuma é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_duracoes_da_entrevista_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_duracoes_da_entrevista_minutos", "minutos >= 1");
        });
        builder.HasKey(definicao => definicao.Id);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculoEIndices(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<DefinicaoDaDuracaoDaEntrevista> builder)
    {
        builder.Property(definicao => definicao.Id).ValueGeneratedNever().HasComment("Identificador da definição.");
        builder.Property(definicao => definicao.ProcessoSeletivoId).HasComment("Processo seletivo a que a análise pertence.");
        builder.Property(definicao => definicao.BancaId).HasComment("Primeira banca que o edital declara para a análise, que a identifica.");
        builder.Property(definicao => definicao.Numero).HasComment("Ordem da definição entre as da mesma análise, a partir de 1.");
        builder.Property(definicao => definicao.Minutos).HasComment("Duração de cada entrevista, em minutos.");
        builder.Property(definicao => definicao.DefinidaEm).HasComment("Data e hora da definição.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DefinicaoDaDuracaoDaEntrevista> builder)
    {
        builder.Property(definicao => definicao.DefinidaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome de quem definiu, no momento da definição, quando informado.");
    }

    private static void ConfigurarVinculoEIndices(EntityTypeBuilder<DefinicaoDaDuracaoDaEntrevista> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_duracoes_da_entrevista_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.Numero }).IsUnique().HasDatabaseName("ux_duracoes_da_entrevista_banca_numero");
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId }).HasDatabaseName("ix_duracoes_da_entrevista_banca_processo");
    }
}
