namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>Configuração EF Core de <see cref="BancaRequerida"/> — filha 0..* de <see cref="FaseCronograma"/>.</summary>
public sealed class BancaRequeridaConfiguration : IEntityTypeConfiguration<BancaRequerida>
{
    public void Configure(EntityTypeBuilder<BancaRequerida> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        ConfigurarTipoDocumentoDoTermo(builder);
        ConfigurarDistribuicaoDosCadastros(builder);
        RestricoesDaFaixaDeIntegrantes.Configurar(builder, "bancas_requeridas");
        ModalidadesDaBancaNoModelo.Configurar(builder, b => b.FiltroDeModalidadesDeclarado, b => b.ModalidadesDaConvocacao, "modalidades_da_banca_de_fase", "BancaRequeridaId");
        ItensDeConferenciaNoModelo.Configurar(builder, b => b.ItensDeConferencia, "itens_de_conferencia_da_fase", "modalidades_do_item_de_fase", "BancaRequeridaId");

        builder.ToTable("bancas_requeridas", tabela => tabela.HasCheckConstraint("ck_bancas_requeridas_consequencia_da_ausencia",
            $"consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ({SqlDosCodigosDeContrato.Lista<ConsequenciaDoDescumprimento>()})"));
        builder.Property(b => b.ConsequenciaDaAusencia).HasMaxLength(30)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasComment("Consequência própria da ausência do candidato à banca.");
        builder.ConfigurarLugarDaBanca(LugarDaBanca.Fase);
        builder.ToTable(tabela => tabela.HasCheckConstraint("ck_bancas_requeridas_forma_da_sessao",
            "((forma_da_sessao IS NULL AND local_da_sessao IS NULL AND endereco_institucional_da_sessao IS NULL) OR " +
            $"(forma_da_sessao = {SqlDosCodigosDeContrato.Literal(FormaDaSessao.Presencial)} AND local_da_sessao IS NOT NULL AND length(btrim(local_da_sessao)) > 0 AND endereco_institucional_da_sessao IS NULL) OR " +
            $"(forma_da_sessao = {SqlDosCodigosDeContrato.Literal(FormaDaSessao.Videoconferencia)} AND local_da_sessao IS NULL AND lower(btrim(endereco_institucional_da_sessao)) LIKE 'https://_%')) IS TRUE"));
        builder.Property(b => b.FormaDaSessao).HasMaxLength(DeclaracoesDaSessaoEDaLiberacao.ComprimentoMaximoDaForma).HasComment("Forma declarada para a sessão da banca.");
        builder.Property(b => b.LocalDaSessao).HasMaxLength(DeclaracoesDaSessaoEDaLiberacao.ComprimentoMaximoDoLocal).HasComment("Local da sessão presencial da banca.");
        builder.Property(b => b.EnderecoInstitucionalDaSessao).HasMaxLength(DeclaracoesDaSessaoEDaLiberacao.ComprimentoMaximoDoEndereco).HasComment("Endereço institucional da videoconferência da banca.");
        builder.Property(b => b.DataDeLiberacaoDaDeclaracao).HasColumnType("timestamp with time zone")
            .HasComment("Instante UTC que libera a declaração de participação.");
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
    private static void ConfigurarDistribuicaoDosCadastros(EntityTypeBuilder<BancaRequerida> builder)
    {
        builder.ToTable("bancas_requeridas", tabela =>
        {
            tabela.HasCheckConstraint("ck_bancas_requeridas_limite_de_cadastros_por_avaliador", "limite_de_cadastros_por_avaliador IS NULL OR limite_de_cadastros_por_avaliador > 0");
            tabela.HasCheckConstraint("ck_bancas_requeridas_forma_de_atribuicao", $"forma_de_atribuicao IS NULL OR forma_de_atribuicao IN ({SqlDosCodigosDeContrato.Lista<FormaDeAtribuicaoAosAvaliadores>()})");
        });
        builder.Property(b => b.LimiteDeCadastrosPorAvaliador).HasComment("Limite de cadastros por avaliador da banca.");
        builder.Property(b => b.FormaDeAtribuicaoAosAvaliadores).HasColumnName("forma_de_atribuicao").HasColumnType("text")
            .HasComment("Forma de atribuição dos cadastros aos avaliadores da banca.");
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
