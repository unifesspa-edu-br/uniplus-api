namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Configuração EF Core dos documentos do resultado.</summary>
public sealed class DocumentoDoResultadoConfiguration : IEntityTypeConfiguration<DocumentoDoResultado>
{
    private const int TamanhoDaSituacao = 20;
    private const int TamanhoDaFalha = 30;
    private const int TamanhoDaAutoria = 255;

    private static readonly string Falhou = SqlDosCodigosDeContrato.Literal(SituacaoDoDocumentoDoResultado.Falhou);
    private static readonly string Pronto = SqlDosCodigosDeContrato.Literal(SituacaoDoDocumentoDoResultado.Pronto);
    private static readonly string Substituido = SqlDosCodigosDeContrato.Literal(SituacaoDoDocumentoDoResultado.Substituido);
    private static readonly string EmGeracao = SqlDosCodigosDeContrato.Literal(SituacaoDoDocumentoDoResultado.EmGeracao);

    public void Configure(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarGeracao(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DocumentoDoResultado> builder) =>
        builder.ToTable("documentos_do_resultado", tabela =>
        {
            tabela.HasComment("Documentos do resultado de um item do edital, pedidos por uma pessoa e gerados pelo sistema. A situação muda ao terminar a geração e, no documento pronto, quando é substituído por outra emissão.");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_situacao", $"situacao IN ({SqlDosCodigosDeContrato.Lista<SituacaoDoDocumentoDoResultado>()})");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_falha", $"falha IN ({SqlDosCodigosDeContrato.Lista<FalhaNaGeracaoDoDocumento>()})");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_falha_da_situacao", $"(falha IS NOT NULL) = (situacao = {Falhou})");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_gerado_em", $"(gerado_em IS NOT NULL) = (situacao IN ({Pronto}, {Substituido}))");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_prazo", "prazo_ate > pedido_em");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_origem", "num_nonnulls(calculo_id, chamada_id) = 1");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_ciclo", "ciclo_do_item >= 1");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_resumo", "resumo_dos_dados ~ '^[0-9a-f]{64}$'");
            tabela.HasCheckConstraint("ck_documentos_do_resultado_versao_do_modelo", "versao_do_modelo >= 1");
        });

    private static void ConfigurarIdentificacao(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        builder.HasKey(d => d.Id).HasName("pk_documentos_do_resultado");
        builder.Property(d => d.Id).ValueGeneratedNever().HasComment("Identificador do documento do resultado.");
        builder.Property(d => d.ProcessoSeletivoId).HasComment("Processo seletivo do resultado.");
        builder.Property(d => d.VersaoConfiguracaoId).HasComment("Versão publicada da configuração de onde saiu a lista de assinantes.");
        builder.Ignore(d => d.Origem);
        builder.Property(d => d.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength).IsRequired()
            .HasComment("Chave do item do edital que publicará o resultado, a mesma da origem.");
        builder.Property(d => d.CicloDoItem).HasComment("Ciclo de divulgação do item do edital, a partir de 1.");
        builder.Property(d => d.CalculoId).HasComment("Cálculo da classificação que o documento mostra; vazio no documento que sai de uma chamada.");
        builder.Property(d => d.ChamadaId).HasComment("Chamada cujo resultado o documento mostra, por valor; vazia no documento que sai de um cálculo.");
        builder.Property(d => d.VersaoDoModelo).HasComment("Versão do que o documento mostra, a da origem no momento do pedido.");
        builder.Property(d => d.ResumoDosDados).HasMaxLength(ResumoSha256.Comprimento).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("SHA-256, em hexadecimal, dos dados de que o documento depende; quando eles mudam, é preciso gerar outro.");
    }

    private static void ConfigurarGeracao(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        builder.Property(d => d.Situacao).HasMaxLength(TamanhoDaSituacao).HasComment("Em que pé está a geração, sem considerar o prazo.");
        builder.Property(d => d.Falha).HasMaxLength(TamanhoDaFalha).HasComment("Por que a geração falhou; vazia nas outras situações.");
        builder.Property(d => d.PedidoEm).HasComment("Instante do pedido.");
        builder.Property(d => d.PrazoAte).HasComment("Instante a partir do qual a geração que não terminou é considerada falha.");
        builder.Property(d => d.GeradoEm).HasComment("Instante em que o documento ficou pronto; vazio nas outras situações.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        builder.Property(d => d.PedidoPorConta).HasMaxLength(TamanhoDaAutoria).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem pediu o documento.");
        builder.Property(d => d.PedidoPorNome).HasMaxLength(TamanhoDaAutoria)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem pediu o documento, no momento do pedido.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        builder.HasOne<CalculoDaClassificacao>().WithMany()
            .HasForeignKey(d => new { d.CalculoId, d.ProcessoSeletivoId, d.ItemDoEdital, d.CicloDoItem })
            .HasPrincipalKey(c => new { c.Id, c.ProcessoSeletivoId, c.ItemDoEdital, c.CicloDoItem })
            .HasConstraintName("fk_documentos_do_resultado_calculo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(d => d.ProcessoSeletivoId)
            .HasConstraintName("fk_documentos_do_resultado_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VersaoConfiguracao>().WithMany().HasForeignKey(d => new { d.VersaoConfiguracaoId, d.ProcessoSeletivoId })
            .HasPrincipalKey(v => new { v.Id, v.ProcessoSeletivoId })
            .HasConstraintName("fk_documentos_do_resultado_versao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Arquivos).WithOne().HasForeignKey(a => a.DocumentoDoResultadoId)
            .HasConstraintName("fk_arquivos_do_resultado_documento").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(d => d.Arquivos).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(d => d.Assinantes).WithOne().HasForeignKey(a => a.DocumentoDoResultadoId)
            .HasConstraintName("fk_assinantes_do_resultado_documento").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(d => d.Assinantes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DocumentoDoResultado> builder)
    {
        // Os índices têm nome na declaração porque dois deles têm as mesmas colunas, e sem nome o EF os trataria como um só.
        builder.HasIndex(d => new { d.ProcessoSeletivoId, d.ItemDoEdital, d.CicloDoItem }, "ux_documentos_do_resultado_calculo_vigente").IsUnique()
            .HasDatabaseName("ux_documentos_do_resultado_calculo_vigente")
            .HasFilter($"calculo_id IS NOT NULL AND situacao IN ({EmGeracao}, {Pronto})");
        builder.HasIndex(d => new { d.ChamadaId, d.ItemDoEdital, d.CicloDoItem }, "ux_documentos_do_resultado_chamada_vigente").IsUnique()
            .HasDatabaseName("ux_documentos_do_resultado_chamada_vigente")
            .HasFilter($"chamada_id IS NOT NULL AND situacao IN ({EmGeracao}, {Pronto})");
        builder.HasIndex(d => new { d.CalculoId, d.ProcessoSeletivoId, d.ItemDoEdital, d.CicloDoItem }, "ix_documentos_do_resultado_calculo").HasDatabaseName("ix_documentos_do_resultado_calculo");
        builder.HasIndex(d => new { d.ProcessoSeletivoId, d.ItemDoEdital, d.CicloDoItem }, "ix_documentos_do_resultado_item").HasDatabaseName("ix_documentos_do_resultado_item");
        builder.HasIndex(d => new { d.VersaoConfiguracaoId, d.ProcessoSeletivoId }).HasDatabaseName("ix_documentos_do_resultado_versao");
    }
}
