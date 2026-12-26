namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>Configuração EF Core de <see cref="BancaRequerida"/> — filha 0..* de <see cref="FaseCronograma"/>.</summary>
public sealed class BancaRequeridaConfiguration : IEntityTypeConfiguration<BancaRequerida>
{
    public void Configure(EntityTypeBuilder<BancaRequerida> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.Property(b => b.PresidenciaPodeRedesignarAnalise).HasComment("Indica se a presidência pode redesignar a análise.");
        builder.Property(b => b.PresidenciaPodeRedesignarRecurso).HasComment("Indica se a presidência pode redesignar o recurso.");
        builder.Property(b => b.BancaQueJulgaORecurso).HasColumnName("banca_que_julga_o_recurso").HasColumnType("text").HasComment("Banca que julga o recurso contra a decisão desta banca.");

        ConfigurarTipoDocumentoDoTermo(builder);
        DeclaracoesDaBancaNoModelo.Configurar(builder, b => b.Distribuicao, b => b.Sessao, b => b.Liberacao, b => b.ImpedeQuemAvaliouDeJulgarORecurso, "bancas_requeridas");
        RestricoesDaFaixaDeIntegrantes.Configurar(builder, "bancas_requeridas");

        builder.ToTable("bancas_requeridas", tabela => tabela.HasComment("Bancas responsáveis por atividades de uma fase do processo seletivo.").HasCheckConstraint("ck_bancas_requeridas_consequencia_da_ausencia",
            $"consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ({SqlDosCodigosDeContrato.Lista<ConsequenciaDoDescumprimento>()})"));
        builder.Property(b => b.ConsequenciaDaAusencia).HasMaxLength(30)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasComment("Consequência própria da ausência do candidato à banca.");
        builder.ConfigurarLugarDaBanca(LugarDaBanca.Fase);
        builder.HasKey(b => b.Id);
        builder.Property<Guid>("ProcessoSeletivoId").HasComment("Processo seletivo ao qual a banca pertence.");
        builder.Property(b => b.Chave)
            .HasConversion<ChaveLocalValueConverter>()
            .HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired()
            .HasComment("Identificador que a parte guarda dentro da configuração publicada; único no processo.");
        builder.Property(b => b.Id).ValueGeneratedNever().HasComment("Identificador da banca.");
        builder.Property(b => b.FaseCronogramaId).HasComment("Identificador da fase à qual a banca pertence.");

        builder.OwnsOne(b => b.Tipo, tipo => tipo.ConfigurarTipoDeBancaCopiado());
        builder.Navigation(b => b.Tipo).IsRequired();
        builder.Property(b => b.PosicaoNoTipo).IsRequired().HasComment("Posição da banca entre as bancas do mesmo tipo.");
        builder.OwnsOne(b => b.RegraDeDeliberacao, regra => regra.ConfigurarRegraDeDeliberacao());

        builder.HasMany(b => b.CandidatosAtendidos)
            .WithOne()
            .HasForeignKey(c => c.BancaRequeridaId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(b => b.CandidatosAtendidos)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
    private static void ConfigurarTipoDocumentoDoTermo(EntityTypeBuilder<BancaRequerida> builder)
    {
        builder.ToTable("bancas_requeridas", tabela => tabela.HasCheckConstraint("ck_bancas_requeridas_tipo_documento_do_termo",
            "(tipo_documento_do_termo_codigo IS NULL AND tipo_documento_do_termo_origem_id IS NULL) OR (tipo_documento_do_termo_codigo IS NOT NULL AND tipo_documento_do_termo_origem_id IS NOT NULL)"));
        builder.Property(b => b.TipoDocumentoDoTermoCodigo).HasMaxLength(TamanhosMaximosDosDocumentos.CodigoDoTipo).HasComment("Código do tipo de documento do termo da banca.");
        builder.Property(b => b.TipoDocumentoDoTermoOrigemId).HasComment("Identificador de origem do tipo de documento do termo da banca.");
        builder.HasIndex(b => b.TipoDocumentoDoTermoOrigemId).HasDatabaseName("ix_bancas_requeridas_tipo_documento_do_termo_origem_id");
    }

}
