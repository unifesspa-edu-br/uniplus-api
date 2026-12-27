namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>Mapeamento de <see cref="BancaDaEtapa"/> — filha de <see cref="EtapaProcesso"/>.</summary>
public sealed class BancaDaEtapaConfiguration : IEntityTypeConfiguration<BancaDaEtapa>
{
    public void Configure(EntityTypeBuilder<BancaDaEtapa> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.Property(b => b.PresidenciaPodeRedesignarAnalise).HasComment("Indica se a presidência pode redesignar a análise.");
        builder.Property(b => b.PresidenciaPodeRedesignarRecurso).HasComment("Indica se a presidência pode redesignar o recurso.");
        builder.Property(b => b.BancaQueJulgaORecurso).HasColumnName("banca_que_julga_o_recurso").HasColumnType("text").HasComment("Banca que julga o recurso contra a decisão desta banca.");

        ConfigurarTipoDocumentoDoTermo(builder);
        DeclaracoesDaBancaNoModelo.Configurar(builder, b => b.Distribuicao, b => b.Sessao, b => b.Liberacao, b => b.ImpedeQuemAvaliouDeJulgarORecurso, "bancas_da_etapa");
        RestricoesDaFaixaDeIntegrantes.Configurar(builder, "bancas_da_etapa");

        builder.ToTable("bancas_da_etapa", tabela => tabela.HasComment("Bancas responsáveis por atividades de uma etapa do processo seletivo.").HasCheckConstraint("ck_bancas_da_etapa_consequencia_da_ausencia",
            $"consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ({SqlDosCodigosDeContrato.Lista<ConsequenciaDoDescumprimento>()})"));
        builder.Property(b => b.ConsequenciaDaAusencia).HasMaxLength(30)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasComment("Consequência própria da ausência do candidato à banca.");
        builder.ConfigurarLugarDaBanca(LugarDaBanca.Etapa);
        builder.HasKey(b => b.Id);
        builder.Property<Guid>("ProcessoSeletivoId").HasComment("Processo seletivo ao qual a banca pertence.");
        builder.Property(b => b.Chave)
            .HasConversion<ChaveLocalValueConverter>()
            .HasColumnName("chave_local").HasMaxLength(ChaveLocal.ComprimentoMaximo).IsRequired()
            .HasComment("Identificador que a parte guarda dentro da configuração publicada; único no processo.");
        builder.Property(b => b.Id).ValueGeneratedNever().HasComment("Identificador da banca.");
        builder.Property(b => b.EtapaProcessoId).HasComment("Identificador da etapa à qual a banca pertence.");
        builder.OwnsOne(b => b.Tipo, tipo => tipo.ConfigurarTipoDeBancaCopiado());
        builder.Navigation(b => b.Tipo).IsRequired();
        builder.OwnsOne(b => b.RegraDeDeliberacao, regra => regra.ConfigurarRegraDeDeliberacao());
        builder.Property(b => b.PosicaoNoTipo).IsRequired().HasComment("Posição da banca entre as bancas do mesmo tipo.");

        // A unicidade do par código e posição, e o índice que atende à busca por lugar e tipo, são a restrição adiada do
        // script de posição única das bancas.
    }
    private static void ConfigurarTipoDocumentoDoTermo(EntityTypeBuilder<BancaDaEtapa> builder)
    {
        builder.ToTable("bancas_da_etapa", tabela => tabela.HasCheckConstraint("ck_bancas_da_etapa_tipo_documento_do_termo",
            "(tipo_documento_do_termo_codigo IS NULL AND tipo_documento_do_termo_origem_id IS NULL) OR (tipo_documento_do_termo_codigo IS NOT NULL AND tipo_documento_do_termo_origem_id IS NOT NULL)"));
        builder.Property(b => b.TipoDocumentoDoTermoCodigo).HasMaxLength(TamanhosMaximosDosDocumentos.CodigoDoTipo).HasComment("Código do tipo de documento do termo da banca.");
        builder.Property(b => b.TipoDocumentoDoTermoOrigemId).HasComment("Identificador de origem do tipo de documento do termo da banca.");
        builder.HasIndex(b => b.TipoDocumentoDoTermoOrigemId).HasDatabaseName("ix_bancas_da_etapa_tipo_documento_do_termo_origem_id");
    }

}
