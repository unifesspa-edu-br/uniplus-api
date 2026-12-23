namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core dos erros que a banca aponta nos cálculos da classificação.</summary>
public sealed class ErroApontadoNoCalculoConfiguration : IEntityTypeConfiguration<ErroApontadoNoCalculo>
{
    private const int TamanhoDaAutoria = 255;

    public void Configure(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarOrigem(builder);
        ConfigurarApontamento(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculosDoProcesso(builder);
        ConfigurarVinculosDoCalculo(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ErroApontadoNoCalculo> builder) =>
        builder.ToTable("erros_apontados_no_calculo", tabela =>
        {
            tabela.HasComment("Erros que a banca aponta por escrito nos cálculos da classificação. Só recebe linhas.");
            tabela.HasCheckConstraint("ck_erros_apontados_no_calculo_alvo", "num_nulls(inscricao_id, oferta_curso_origem_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_erros_apontados_no_calculo_ciclo", "ciclo_do_item >= 1");
            tabela.HasCheckConstraint("ck_erros_apontados_no_calculo_cifra", RestricaoDoTextoCifrado.Tamanho("texto_do_erro_cifrado"));
        });

    private static void ConfigurarOrigem(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.HasKey(a => a.Id).HasName("pk_erros_apontados_no_calculo");
        builder.Property(a => a.Id).ValueGeneratedNever().HasComment("Identificador do apontamento.");
        builder.Property(a => a.ProcessoSeletivoId).HasComment("Processo seletivo do apontamento.");
        builder.Property(a => a.BancaId).HasComment("Banca que apontou o erro.");
        builder.Property(a => a.CalculoId).HasComment("Cálculo da classificação em que o erro foi apontado.");
        builder.Property(a => a.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength).IsRequired()
            .HasComment("Chave do item do edital que publicará o resultado, a mesma do cálculo.");
        builder.Property(a => a.CicloDoItem).HasComment("Ciclo de divulgação do item do edital, a partir de 1.");
    }

    private static void ConfigurarApontamento(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.Property(a => a.InscricaoId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Inscrição apontada; vazia, como o curso, quando o erro é do cálculo inteiro.");
        builder.Property(a => a.OfertaCursoOrigemId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Oferta de curso da inscrição apontada; vazia quando o erro é do cálculo inteiro.");
        builder.Property(a => a.TextoDoErro).HasColumnName("texto_do_erro_cifrado")
            .HasConversion(v => v.ParaBytes(), v => TextoSensivelCifrado.Reidratar(v))
            .HasColumnType("bytea").IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Texto do erro apontado, guardado cifrado.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.Property(a => a.ApontadoPorConta).HasMaxLength(TamanhoDaAutoria).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta do integrante da banca que apontou o erro.");
        builder.Property(a => a.ApontadoPorNome).HasMaxLength(TamanhoDaAutoria)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem apontou, no momento do apontamento.");
        builder.Property(a => a.ApontadoEm).HasComment("Instante do apontamento.");
    }

    private static void ConfigurarVinculosDoProcesso(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(a => a.ProcessoSeletivoId)
            .HasConstraintName("fk_erros_apontados_no_calculo_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(a => new { a.BancaId, a.ProcessoSeletivoId })
            .HasPrincipalKey(b => new { b.Id, b.ProcessoSeletivoId })
            .HasConstraintName("fk_erros_apontados_no_calculo_banca").OnDelete(DeleteBehavior.Restrict);
    }

    // A pessoa é conferida pela participação dela no cálculo, e o banco não a confere quando o erro é do cálculo inteiro.
    private static void ConfigurarVinculosDoCalculo(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.HasOne<CalculoDaClassificacao>().WithMany()
            .HasForeignKey(a => new { a.CalculoId, a.ProcessoSeletivoId, a.ItemDoEdital, a.CicloDoItem })
            .HasPrincipalKey(c => new { c.Id, c.ProcessoSeletivoId, c.ItemDoEdital, c.CicloDoItem })
            .HasConstraintName("fk_erros_apontados_no_calculo_calculo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ParticipacaoNoCalculo>().WithMany()
            .HasForeignKey(a => new { a.CalculoId, a.InscricaoId, a.OfertaCursoOrigemId })
            .HasConstraintName("fk_erros_apontados_no_calculo_participacao").IsRequired(false).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<ErroApontadoNoCalculo> builder)
    {
        builder.HasIndex(a => new { a.BancaId, a.ProcessoSeletivoId }).HasDatabaseName("ix_erros_apontados_no_calculo_banca");
        builder.HasIndex(a => new { a.CalculoId, a.InscricaoId, a.OfertaCursoOrigemId })
            .HasDatabaseName("ix_erros_apontados_no_calculo_participacao");
        builder.HasIndex(a => a.ProcessoSeletivoId).HasDatabaseName("ix_erros_apontados_no_calculo_processo");
        builder.HasIndex(a => new { a.CalculoId, a.ProcessoSeletivoId, a.ItemDoEdital, a.CicloDoItem })
            .HasDatabaseName("ix_erros_apontados_no_calculo_calculo");
    }
}
