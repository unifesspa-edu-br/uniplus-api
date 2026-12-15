namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

internal static class PublicacaoComContextoOwnedConfiguration
{
    internal static void ConfigurarPublicacaoComContexto(this EntityTypeBuilder<AtoDoProcesso> ato)
    {
        ato.OwnsOne(a => a.PublicacaoComContexto, ConfigurarPublicacao);
    }

    private static void ConfigurarPublicacao(OwnedNavigationBuilder<AtoDoProcesso, PublicacaoDoItemDoEdital> publicacao)
    {
        publicacao.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        publicacao.ToTable("publicacoes_com_contexto", ConfigurarTabela);
        publicacao.WithOwner().HasForeignKey("AtoId").HasConstraintName("fk_publicacoes_com_contexto_ato_do_processo");
        publicacao.OwnedEntityType.FindOwnership()!.DeleteBehavior = DeleteBehavior.Restrict;
        publicacao.HasKey("AtoId");
        ConfigurarColunas(publicacao);
        ConfigurarGeradas(publicacao);
        publicacao.OwnsOne(p => p.Contexto, ConfigurarContexto);
        publicacao.Navigation(p => p.Contexto).IsRequired();
    }

    private static void ConfigurarColunas(OwnedNavigationBuilder<AtoDoProcesso, PublicacaoDoItemDoEdital> publicacao)
    {
        publicacao.Property<Guid>("AtoId").HasColumnName("ato_id").HasComment("Ato que publicou o item.");
        publicacao.Property<Guid>("ProcessoSeletivoId").IsRequired().HasComment("Processo seletivo da publicação.");
        publicacao.Property(p => p.Item).HasConversion<IdentidadeDoItemDoEditalValueConverter>().HasColumnName("item_do_edital")
            .HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength).IsRequired().HasComment("Identidade do item na versão do edital.");
        publicacao.Property(p => p.Ciclo).IsRequired().HasComment("Número do ciclo da publicação, a partir de um.");
        publicacao.Property(p => p.PublicacaoSubstituidaId).HasColumnName("antecessora_ato_id").HasComment("Ato da publicação original do ciclo anterior.");
    }

    private static void ConfigurarGeradas(OwnedNavigationBuilder<AtoDoProcesso, PublicacaoDoItemDoEdital> publicacao)
    {
        publicacao.Property<bool>("PublicadaPorBanca").HasComputedColumnSql("banca_id IS NOT NULL", stored: true).HasComment("Indica se a publicação é por banca.");
        publicacao.Property<int>("CicloDaAntecessora").HasComputedColumnSql("ciclo - 1", stored: true).HasComment("Ciclo da publicação anterior.");
        publicacao.Property<string>("TipoDeAtoDoItem").HasComputedColumnSql("split_part(item_do_edital, '|', 2)", stored: true).HasComment("Tipo de ato declarado na identidade do item.");
        publicacao.Property<string>("PapelDoItem").HasComputedColumnSql("split_part(item_do_edital, '|', 3)", stored: true).HasComment("Papel declarado na identidade do item.");
        publicacao.Property<bool>("AtoOriginalComContexto").HasComputedColumnSql("true", stored: true).HasComment("Exige que o ato seja original e aceite contexto.");
    }

    private static void ConfigurarContexto(OwnedNavigationBuilder<PublicacaoDoItemDoEdital, ContextoDaPublicacao> contexto)
    {
        contexto.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        contexto.Property(c => c.ChamadaId).HasColumnName("chamada_id").IsRequired().HasComment("Chamada da publicação, identificada por valor.");
        contexto.Property(c => c.VersaoDaConfiguracaoId).HasColumnName("versao_configuracao_id").IsRequired().HasComment("Versão da configuração que rege a chamada.");
        contexto.Property(c => c.BancaId).HasColumnName("banca_id").HasComment("Banca que publica o item; nula na publicação consolidada.");
    }

    private static void ConfigurarTabela(OwnedNavigationTableBuilder<AtoDoProcesso, PublicacaoDoItemDoEdital> tabela)
    {
        tabela.HasComment("Publicações de itens do edital identificadas por chamada, ciclo e banca.");
        tabela.HasCheckConstraint("ck_publicacoes_com_contexto_ciclo_minimo", "ciclo >= 1");
        tabela.HasCheckConstraint("ck_publicacoes_com_contexto_antecessora", "(antecessora_ato_id IS NOT NULL) = (ciclo > 1)");
        tabela.HasCheckConstraint("ck_publicacoes_com_contexto_sem_autorreferencia", "antecessora_ato_id IS NULL OR antecessora_ato_id <> ato_id");
        tabela.HasCheckConstraint("ck_publicacoes_com_contexto_chave_do_item", "item_do_edital ~ '^(fase:|etapa:)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\\|[^|[:space:]]+\\|(PRELIMINAR|DEFINITIVO)$'");
    }
}
