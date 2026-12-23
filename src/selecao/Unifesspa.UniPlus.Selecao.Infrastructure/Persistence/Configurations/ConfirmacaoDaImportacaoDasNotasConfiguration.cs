namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Configuração EF Core das confirmações de que a importação das notas do ENEM terminou.</summary>
public sealed class ConfirmacaoDaImportacaoDasNotasConfiguration : IEntityTypeConfiguration<ConfirmacaoDaImportacaoDasNotas>
{
    private const int TamanhoDoResumo = 64;
    private const int TamanhoDaAutoria = 255;

    public void Configure(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder) =>
        builder.ToTable("confirmacoes_das_notas_do_enem", tabela =>
        {
            tabela.HasComment("Confirmações de que a importação das notas do ENEM de uma etapa terminou. Só recebe linhas: confirmar de novo cria outra.");
            tabela.HasCheckConstraint("ck_confirmacoes_das_notas_do_enem_resumo", "resumo_das_entradas ~ '^[0-9a-f]{64}$'");
        });

    private static void ConfigurarIdentificacao(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder)
    {
        builder.HasKey(c => c.Id).HasName("pk_confirmacoes_das_notas_do_enem");
        builder.Property(c => c.Id).ValueGeneratedNever().HasComment("Identificador da confirmação.");
        builder.Property(c => c.ProcessoSeletivoId).HasComment("Processo seletivo da importação confirmada.");
        builder.Property(c => c.EtapaProcessoId)
            .HasComment("A etapa de nota do ENEM, guardada por valor e sem chave estrangeira: pertence à configuração do processo, que a retificação recria.");
        builder.Property(c => c.TipoFaseOrigemId).HasComment("Tipo da fase do cronograma em que a banca atuou.");
        builder.Property(c => c.VersaoConfiguracaoId).HasComment("Versão da configuração em que o acesso à confirmação foi decidido.");
        builder.Property(c => c.BancaId).HasComment("Identidade permanente da banca cuja presidência confirmou.");
        builder.Property(c => c.ResumoDasEntradas).HasMaxLength(TamanhoDoResumo)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("SHA-256, em hexadecimal, dos dados que o cálculo leria na confirmação; vazio quando algo impedia o cálculo.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder)
    {
        builder.Property(c => c.ConfirmadaEm).HasComment("Instante da confirmação.");
        builder.Property(c => c.ConfirmadaPorConta).HasMaxLength(TamanhoDaAutoria).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem confirmou.");
        builder.Property(c => c.ConfirmadaPorNome).HasMaxLength(TamanhoDaAutoria)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem confirmou, no momento da confirmação.");
    }

    // A versão e a banca vão junto do processo, para o banco recusar as de outro processo.
    private static void ConfigurarVinculos(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(c => c.ProcessoSeletivoId)
            .HasConstraintName("fk_confirmacoes_das_notas_do_enem_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(c => new { c.VersaoConfiguracaoId, c.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_confirmacoes_das_notas_do_enem_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(c => new { c.BancaId, c.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_confirmacoes_das_notas_do_enem_banca").OnDelete(DeleteBehavior.Restrict);
    }

    // Uma confirmação nova só existe depois de algo posterior à anterior, então duas da mesma etapa nunca têm o mesmo instante.
    private static void ConfigurarIndices(EntityTypeBuilder<ConfirmacaoDaImportacaoDasNotas> builder)
    {
        builder.HasIndex(c => new { c.ProcessoSeletivoId, c.EtapaProcessoId, c.ConfirmadaEm }).IsUnique()
            .IsDescending(false, false, true).HasDatabaseName("ux_confirmacoes_das_notas_do_enem_etapa");
        builder.HasIndex(c => new { c.VersaoConfiguracaoId, c.ProcessoSeletivoId }).HasDatabaseName("ix_confirmacoes_das_notas_do_enem_versao");
        builder.HasIndex(c => new { c.BancaId, c.ProcessoSeletivoId }).HasDatabaseName("ix_confirmacoes_das_notas_do_enem_banca");
    }
}
