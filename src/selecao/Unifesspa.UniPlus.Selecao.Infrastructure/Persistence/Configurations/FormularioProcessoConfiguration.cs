namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

/// <summary>
/// Configuração EF Core de <see cref="FormularioProcesso"/> (UNI-REQ-0144): filho de
/// <c>ProcessoSeletivo</c>, identificado no processo pelo código, com as páginas em cascata. A chave alternativa
/// (processo, código) é a que a exigência de documento cita.
/// </summary>
public sealed class FormularioProcessoConfiguration : IEntityTypeConfiguration<FormularioProcesso>
{
    public void Configure(EntityTypeBuilder<FormularioProcesso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("formularios_processo", t =>
        {
            t.HasCheckConstraint("ck_formularios_processo_codigo_formato", $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            t.HasCheckConstraint("ck_formularios_processo_modelo_origem_completo",
                "(modelo_origem_id IS NULL AND modelo_origem_codigo IS NULL AND modelo_origem_nome IS NULL) "
                + "OR (modelo_origem_id IS NOT NULL AND modelo_origem_codigo IS NOT NULL AND modelo_origem_nome IS NOT NULL)");
            t.HasCheckConstraint("ck_formularios_processo_consequencia_da_falta_de_envio",
                $"consequencia_da_falta_de_envio IS NULL OR consequencia_da_falta_de_envio IN ({SqlDosCodigosDeContrato.Lista<ConsequenciaDoDescumprimento>()})");
        });
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Titulo).HasMaxLength(FormaDoCabecalho.TituloMaxLength);
        builder.Property(f => f.Codigo)
            .HasConversion<CodigoDoFormularioValueConverter>()
            .HasMaxLength(CodigoDoFormulario.TamanhoMaximo).IsRequired()
            .HasComment("Código que identifica o formulário no processo; único no processo.");
        builder.Property(f => f.Obrigatorio).IsRequired()
            .HasComment("Indica se o candidato é obrigado a enviar o formulário.");
        builder.OwnsOne(f => f.ModeloDeOrigem, ConfigurarModeloDeOrigem);
        builder.OwnsOne(f => f.PrazoDeEnvio, prazo =>
        {
            prazo.ClassificaPorPadrao(ClassificacaoDeProtecao.Publico);
            prazo.Property(p => p.Inicio).HasColumnName("inicio_do_envio").HasColumnType("timestamptz").HasComment("Início próprio do envio do formulário.");
            prazo.Property(p => p.Fim).HasColumnName("fim_do_envio").HasColumnType("timestamptz").HasComment("Fim próprio do envio do formulário.");
            prazo.Ignore(p => p.Completa);
            prazo.Ignore(p => p.Invertida);
            prazo.Ignore(p => p.ExtremoAusente);
        });
        builder.Property(f => f.ConsequenciaDaFaltaDeEnvio).HasMaxLength(30)
            .ClassificaComo(ClassificacaoDeProtecao.Publico)
            .HasComment("Consequência própria da falta de envio do formulário pelo candidato, nula quando o edital não a declara.");
        builder.Property(f => f.EtapaProdutoraChave).HasColumnName("etapa_produtora_chave").HasMaxLength(ChaveLocal.ComprimentoMaximo)
            .HasComment("Nome-chave da etapa em que são produzidos os dados do formulário.");
        builder.Property(f => f.PermiteEnviarComOCadastroEmAnalise).HasColumnName("permite_enviar_com_o_cadastro_em_analise")
            .HasColumnType("boolean").HasComment("Indica se o envio é permitido com o cadastro em análise; ausente, o envio é permitido.");
        builder.Ignore(f => f.Estrutura);
        builder.Ignore(f => f.Declarado);

        builder.HasAlternateKey(f => new { f.ProcessoSeletivoId, f.Codigo })
            .HasName("ux_formularios_processo_processo_codigo");

        builder.HasMany(f => f.Paginas)
            .WithOne()
            .HasForeignKey(e => e.FormularioProcessoId)
            .HasConstraintName("fk_paginas_do_formulario_formulario_processo")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(f => f.Paginas).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarModeloDeOrigem(OwnedNavigationBuilder<FormularioProcesso, ModeloDeOrigem> modelo)
    {
        modelo.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        modelo.Property(m => m.Id).HasColumnName("modelo_origem_id").IsRequired()
            .HasComment("Identificador do modelo de formulário de origem, nulo quando não há modelo.");
        modelo.Property(m => m.Codigo).HasColumnName("modelo_origem_codigo").HasMaxLength(ModeloDeOrigem.CodigoMaxLength).IsRequired()
            .HasComment("Código copiado do modelo de formulário de origem, nulo quando não há modelo.");
        modelo.Property(m => m.Nome).HasColumnName("modelo_origem_nome").HasMaxLength(ModeloDeOrigem.NomeMaxLength).IsRequired()
            .HasComment("Nome copiado do modelo de formulário de origem, nulo quando não há modelo.");
    }
}

/// <summary>Configuração EF Core de <see cref="PaginaDoFormulario"/>: código e ordem únicos no formulário.</summary>
public sealed class PaginaDoFormularioConfiguration : IEntityTypeConfiguration<PaginaDoFormulario>
{
    public void Configure(EntityTypeBuilder<PaginaDoFormulario> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("paginas_do_formulario", t =>
        {
            t.HasCheckConstraint("ck_paginas_do_formulario_codigo_formato", $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");
            t.HasCheckConstraint("ck_paginas_do_formulario_tipo", $"tipo IN ({SqlDosCodigosDeContrato.Lista<TipoPaginaFormulario>()})");
            t.HasCheckConstraint("ck_paginas_do_formulario_bloco", $"bloco IS NULL OR bloco IN ({SqlDosCodigosDeContrato.Lista<BlocoSistema>()})");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Codigo).HasMaxLength(FormaDaPagina.CodigoMaxLength).IsRequired();
        builder.Property(e => e.Ordem).IsRequired();
        builder.Property(e => e.Tipo).HasMaxLength(TamanhoDoCodigoDeContrato.Maximo).IsRequired()
            .HasComment("O que a página é.");
        builder.Property(e => e.Bloco).HasMaxLength(TamanhoDoCodigoDeContrato.Maximo)
            .HasComment("O bloco que o sistema monta; nulo na seção.");
        builder.Property(e => e.Titulo).HasMaxLength(FormaDaPagina.TituloMaxLength).IsRequired();
        builder.Property(e => e.Descricao).HasMaxLength(FormaDaPagina.TextoMaxLength);
        builder.Property(e => e.Aviso).HasMaxLength(FormaDaPagina.TextoMaxLength);
        builder.Property(e => e.Exibicao)
            .HasConversion(ConversoresDeRegras.Predicado, ConversoresDeRegras.ComparadorDePredicado)
            .HasColumnType("jsonb");
        builder.Ignore(e => e.Estrutura);
        builder.Ignore(e => e.DadosCitados);
        builder.Ignore(e => e.Condicoes);

        builder.HasIndex(e => new { e.FormularioProcessoId, e.Codigo })
            .IsUnique()
            .HasDatabaseName("ux_paginas_do_formulario_formulario_codigo");
        builder.HasIndex(e => new { e.FormularioProcessoId, e.Ordem })
            .IsUnique()
            .HasDatabaseName("ux_paginas_do_formulario_formulario_ordem");
    }
}
