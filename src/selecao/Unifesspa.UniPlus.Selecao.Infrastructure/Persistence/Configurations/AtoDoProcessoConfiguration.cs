namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class AtoDoProcessoConfiguration : IEntityTypeConfiguration<AtoDoProcesso>
{
    public void Configure(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable("atos_do_processo", MapearRestricoes);
        builder.HasKey(a => a.Id);
        // Permite que outra tabela aponte para o ato e o banco confira que é do mesmo processo.
        builder.HasAlternateKey(a => new { a.Id, a.ProcessoSeletivoId }).HasName("uq_atos_do_processo_id_processo");

        MapearIdentificacao(builder);
        MapearDocumentosEPolitica(builder);
        MapearItemDoEdital(builder);
        MapearVinculos(builder);
        MapearIndices(builder);
        builder.Ignore(a => a.OcorrenciaDaPublicacao);
        builder.ConfigurarPublicacaoComContexto();
        builder.ConfigurarPreliminaresDoDefinitivo();
    }

    private static void MapearRestricoes(TableBuilder<AtoDoProcesso> tabela)
    {
        tabela.HasComment("Atos que o processo seletivo publicou (edital, retificação, avisos, resultados), com os documentos vinculados, o item do edital cumprido, o ciclo desse item e a cadeia de correção.");

        // Só a publicação original do item (com item e sem ato corrigido) tem ciclo.
        tabela.HasCheckConstraint(
            "ck_atos_do_processo_ciclo_so_na_original",
            "(item_do_edital IS NOT NULL AND ato_corrigido_id IS NULL) = (ciclo_do_item IS NOT NULL)");
        tabela.HasCheckConstraint("ck_atos_do_processo_ciclo_minimo", "ciclo_do_item IS NULL OR ciclo_do_item >= 1");
        // A publicação do ciclo seguinte ao primeiro substitui a do ciclo anterior; a do primeiro não substitui nenhuma.
        tabela.HasCheckConstraint(
            "ck_atos_do_processo_substituida",
            "(publicacao_substituida_id IS NOT NULL) = (COALESCE(ciclo_do_item, 0) > 1)");
    }

    private static void MapearIdentificacao(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        // O Id é o AtoId que a Seleção decidiu (e não um Guid gerado pelo banco).
        builder.Property(a => a.Id).ValueGeneratedNever()
            .HasComment("Identificador do ato, decidido pela Seleção e igual ao do registro do ato em Publicações.");
        builder.Property(a => a.ProcessoSeletivoId).HasComment("Processo seletivo que publicou o ato.");
        builder.Property<bool>("AceitaIdentidadeComContexto")
            .HasComputedColumnSql("ato_corrigido_id IS NULL AND item_do_edital IS NULL AND ciclo_do_item IS NULL AND publicacao_substituida_id IS NULL", stored: true)
            .HasComment("Indica se o ato original aceita uma publicação com contexto.");
        builder.Property(a => a.TipoCodigo).HasMaxLength(AtoDoProcesso.TipoCodigoMaxLength).IsRequired()
            .HasComment("Código do tipo do ato no catálogo de Publicações.");
        builder.Property(a => a.TipoNome).HasMaxLength(AtoDoProcesso.TipoNomeMaxLength).IsRequired()
            .HasComment("Nome do tipo do ato, como o catálogo o declarava na publicação.");
        builder.Property(a => a.Numero).HasMaxLength(AtoDoProcesso.NumeroMaxLength)
            .HasComment("Número do ato, quando o tipo o tem.");
        builder.Property(a => a.DataDoAto)
            .HasComment("Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.");
        builder.Property(a => a.Assinante).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(AtoDoProcesso.AssinanteMaxLength).IsRequired()
            .HasComment("Quem assina o ato.");
        builder.Property(a => a.PublicadoEm).IsRequired()
            .HasComment("Data e hora da divulgação do ato, lidas uma só vez do relógio no momento da publicação.");
        builder.Property(a => a.IdentificadorNoEnderecoWebDaUnidadeAdministradora).HasMaxLength(AtoDoProcesso.IdentificadorNoEnderecoWebDaUnidadeAdministradoraMaxLength).IsRequired()
            .HasComment("Identificador no endereço web da unidade administradora copiado da versão divulgada, usado na chave do documento no acervo.");
        builder.Property(a => a.IdentificadorLegivelDoProcesso).HasMaxLength(AtoDoProcesso.IdentificadorLegivelMaxLength).IsRequired()
            .HasComment("Identificador legível do processo copiado da versão divulgada, usado na chave do documento no acervo.");

        // A ordem de registro é do banco, e o registro sob a trava do processo a torna a ordem real entre os atos dele.
        builder.Property(a => a.OrdemDeRegistro).UseIdentityAlwaysColumn().ValueGeneratedOnAdd()
            .HasComment("Ordem em que os atos foram registrados, dada pelo banco; desempata atos do mesmo processo gravados no mesmo instante.");
        builder.Property(a => a.CreatedAt).HasComment("Data e hora em que o registro do ato foi criado.");
        builder.Property(a => a.UpdatedAt).HasComment("Data e hora da última alteração do registro do ato.");
    }

    private static void MapearDocumentosEPolitica(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        builder.Property(a => a.DocumentoPrincipalId)
            .HasComment("Documento a publicar, já confirmado, que é o principal do ato.");
        builder.Property(a => a.AtoCorrigidoId)
            .HasComment("Ato que este corrige, quando é errata ou retificação. Por valor, sem chave estrangeira, porque o ato é de Publicações.");
        builder.Property(a => a.MotivoDaCorrecao).HasMaxLength(AtoDoProcesso.MotivoDaCorrecaoMaxLength)
            .HasComment("Motivo da correção; presente se e somente se o ato corrige outro.");
        builder.Property(a => a.PoliticaDeDivulgacaoConfirmadaEm)
            .HasComment("Data e hora em que o usuário confirmou que o documento segue a política de divulgação do certame; vazio quando a confirmação não foi pedida.");
        builder.Property(a => a.PoliticaDeDivulgacaoConfirmadaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(AtoDoProcesso.ContaIdMaxLength)
            .HasComment("Conta do usuário que confirmou a política de divulgação; vazio quando a confirmação não foi pedida.");
    }

    private static void MapearItemDoEdital(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        builder.Property(a => a.ItemDoEdital).HasMaxLength(IdentidadeDoItemDoEdital.ChaveMaxLength)
            .HasComment("Item de fase ou de etapa que o ato cumpre, identificado pelo lugar, pelo tipo de ato e pelo papel, que valem em qualquer versão do edital. Sem chave estrangeira: o item vive no documento congelado da versão.");
        builder.Property(a => a.CicloDoItem)
            .HasComment("Número do ciclo do item do edital que esta publicação original abre, a partir de 1. Existe só na publicação original do item; correções não têm ciclo. A cada nova retificação que exige novo resultado do item, o ciclo seguinte é gravado com a publicação que ele substitui.");
        builder.Property(a => a.PublicacaoSubstituidaId)
            .HasComment("Publicação original do ciclo anterior do mesmo item que esta substitui. Presente se e somente se o ciclo é maior que 1. Por valor, sem chave estrangeira.");
    }

    private static void MapearVinculos(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        // Vínculo por FK ao processo, sem navegação inversa: o registro não é filho do agregado. O
        // processo é soft-deletable e nunca emite DELETE, então o vínculo é Restrict e não carrega
        // uma remoção em cascata que jamais dispararia.
        builder.HasOne<ProcessoSeletivo>()
            .WithMany()
            .HasForeignKey(a => a.ProcessoSeletivoId)
            .OnDelete(DeleteBehavior.Restrict);

        // O principal é um documento a publicar confirmado, imutável e nunca removido pela rotina de
        // pendentes; a FK impede que o registro aponte para um documento que não existe. Sem unicidade:
        // a retificação do edital pode reaproveitar o documento do ato anterior.
        builder.HasOne<DocumentoAPublicar>()
            .WithMany()
            .HasForeignKey(a => a.DocumentoPrincipalId)
            .HasConstraintName("fk_atos_do_processo_documento_a_publicar_principal")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(a => a.Anexos)
            .WithOne()
            .HasForeignKey(x => x.AtoDoProcessoId)
            .HasConstraintName("fk_anexos_do_ato_do_processo_ato_do_processo")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Anexos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void MapearIndices(EntityTypeBuilder<AtoDoProcesso> builder)
    {
        builder.HasIndex(a => a.OrdemDeRegistro).IsUnique().HasDatabaseName("ux_atos_do_processo_ordem_de_registro");
        builder.HasIndex("Id", "ProcessoSeletivoId", "TipoCodigo", "AceitaIdentidadeComContexto")
            .IsUnique().HasDatabaseName("ux_atos_do_processo_alvo_do_contexto");

        // Sem FK: o ato corrigido pode ser o que criou uma versão ou outro registro, e ele é do
        // Publicações (ADR-0061). Único: a cadeia de correção é linear (ADR-0103), e o Publicações só
        // enxerga a correção depois de registrá-la — duas correções simultâneas do mesmo ato, ainda sem
        // registro no Publicações, só são barradas aqui.
        builder.HasIndex(a => a.AtoCorrigidoId)
            .IsUnique()
            .HasFilter("ato_corrigido_id IS NOT NULL")
            .HasDatabaseName("ux_atos_do_processo_ato_corrigido");

        // Cada item que o edital declara tem uma única publicação original por ciclo: a que não corrige ato
        // algum. O item é identificado pelo lugar, o tipo de ato e o papel, que valem em qualquer versão
        // do edital; o Id do produto muda entre versões e não serviria à unicidade. A correção de um item
        // publicado leva o mesmo item, não tem ciclo e aponta o ato corrigido, e por isso fica fora do índice.
        // Duas publicações simultâneas do mesmo item e ciclo só são barradas aqui.
        builder.HasIndex(a => new { a.ProcessoSeletivoId, a.ItemDoEdital, a.CicloDoItem })
            .IsUnique()
            .HasFilter("item_do_edital IS NOT NULL AND ato_corrigido_id IS NULL")
            .HasDatabaseName("ux_atos_do_processo_item_original");

        // A consulta administrativa filtra por processo e entrega do mais recente para o mais
        // antigo; as colunas descendentes evitam o passo de ordenação.
        builder.HasIndex(a => new { a.ProcessoSeletivoId, a.PublicadoEm, a.OrdemDeRegistro })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_atos_do_processo_processo_recentes");
    }
}
