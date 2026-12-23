namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core dos cálculos da classificação registrados.</summary>
public sealed class CalculoDaClassificacaoConfiguration : IEntityTypeConfiguration<CalculoDaClassificacao>
{
    private const int TamanhoDaSituacao = 30;
    private const int TamanhoDoResumo = 64;
    private const int TamanhoDaAutoria = 255;

    public void Configure(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarResultado(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarChaveEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<CalculoDaClassificacao> builder) =>
        builder.ToTable("calculos_da_classificacao", tabela =>
        {
            tabela.HasComment("Cálculos da classificação do processo inteiro, cada um para um item do edital. Só recebe linhas: calcular de novo cria outro cálculo.");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_ciclo", "ciclo_do_item >= 1");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_numero", "numero_do_calculo >= 1");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_versao_do_calculo", "versao_do_calculo >= 1");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoCalculo>()})");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_resumo_das_entradas", "resumo_das_entradas ~ '^[0-9a-f]{64}$'");
            tabela.HasCheckConstraint("ck_calculos_da_classificacao_resumo_do_resultado", "resumo_do_resultado ~ '^[0-9a-f]{64}$'");
        });

    private static void ConfigurarIdentificacao(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        builder.HasKey(c => c.Id).HasName("pk_calculos_da_classificacao");
        // Permite que outra tabela aponte para o cálculo e o banco confira que é do mesmo processo.
        builder.HasAlternateKey(c => new { c.Id, c.ProcessoSeletivoId }).HasName("uq_calculos_da_classificacao_id_processo");
        builder.Property(c => c.Id).ValueGeneratedNever().HasComment("Identificador do cálculo.");
        builder.Property(c => c.ProcessoSeletivoId).HasComment("Processo seletivo calculado.");
        builder.Property(c => c.VersaoConfiguracaoId).HasComment("Versão publicada da configuração que o cálculo leu.");
        builder.Property(c => c.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength).IsRequired()
            .HasComment("Chave do item do edital que publicará o resultado, estável entre as versões.");
        builder.Property(c => c.CicloDoItem).HasComment("Ciclo de divulgação do item do edital, a partir de 1.");
        builder.Property(c => c.NumeroDoCalculo).HasComment("Número do cálculo no mesmo item e ciclo, a partir de 1; o maior é o mais recente.");
    }

    private static void ConfigurarResultado(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        builder.Property(c => c.VersaoDoCalculo).HasComment("Versão da forma de calcular usada pelo sistema, a partir de 1.");
        builder.Property(c => c.Situacao).HasMaxLength(TamanhoDaSituacao).HasComment("Como o cálculo terminou.");
        builder.Property(c => c.ResumoDasEntradas).HasMaxLength(TamanhoDoResumo).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("SHA-256, em hexadecimal, dos dados que o cálculo leu.");
        builder.Property(c => c.ResumoDoResultado).HasMaxLength(TamanhoDoResumo).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("SHA-256, em hexadecimal, do resultado; igual em dois cálculos com o mesmo resultado.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        builder.Property(c => c.CalculadoEm).HasComment("Instante do cálculo.");
        builder.Property(c => c.CalculadoPorConta).HasMaxLength(TamanhoDaAutoria).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem pediu o cálculo.");
        builder.Property(c => c.CalculadoPorNome).HasMaxLength(TamanhoDaAutoria)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem pediu o cálculo, no momento do pedido.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(c => c.ProcessoSeletivoId)
            .HasConstraintName("fk_calculos_da_classificacao_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(c => new { c.VersaoConfiguracaoId, c.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_calculos_da_classificacao_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Ofertas).WithOne().HasForeignKey(o => o.CalculoId)
            .HasConstraintName("fk_ofertas_do_calculo_calculo").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(c => c.Ofertas).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(c => c.Inscricoes).WithOne().HasForeignKey(i => i.CalculoId)
            .HasConstraintName("fk_inscricoes_no_calculo_calculo").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(c => c.Inscricoes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    // A chave alternativa permite que outra tabela aponte para o cálculo e o banco confira que é do mesmo processo, item e ciclo.
    private static void ConfigurarChaveEIndices(EntityTypeBuilder<CalculoDaClassificacao> builder)
    {
        builder.HasAlternateKey(c => new { c.Id, c.ProcessoSeletivoId, c.ItemDoEdital, c.CicloDoItem })
            .HasName("uq_calculos_da_classificacao_id_processo_item_ciclo");
        builder.HasIndex(c => new { c.ProcessoSeletivoId, c.ItemDoEdital, c.CicloDoItem, c.NumeroDoCalculo }).IsUnique()
            .HasDatabaseName("ux_calculos_da_classificacao_numero");
        builder.HasIndex(c => new { c.VersaoConfiguracaoId, c.ProcessoSeletivoId }).HasDatabaseName("ix_calculos_da_classificacao_versao");
    }
}
