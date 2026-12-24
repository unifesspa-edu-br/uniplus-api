namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParecerDaBancaConfiguration : IEntityTypeConfiguration<ParecerDaBanca>
{
    public void Configure(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificadores(builder);
        ConfigurarAutoria(builder);
        ConfigurarComprovantes(builder);
        ConfigurarConteudo(builder);
        ConfigurarMarcacoes(builder);
        ConfigurarAtribuicao(builder);
        ConfigurarVotacao(builder);
        ConfigurarSubstituicao(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.ToTable("pareceres_da_banca", static tabela =>
        {
            tabela.HasComment("Pareceres sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_pareceres_da_banca_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_pareceres_da_banca_atribuicao_ou_votacao", "num_nonnulls(atribuicao_id, votacao_id) = 1");
            tabela.HasCheckConstraint("ck_pareceres_da_banca_primeiro", "(numero = 1) = (parecer_substituido_id IS NULL)");
            tabela.HasCheckConstraint("ck_pareceres_da_banca_substituido", "parecer_substituido_id <> id");
            tabela.HasCheckConstraint("ck_pareceres_da_banca_cifra", RestricaoDoTextoCifrado.TamanhoDoParecer("conteudo_cifrado"));
            tabela.HasCheckConstraint("ck_pareceres_da_banca_marcacoes_cifra",
                RestricaoDoTextoCifrado.TamanhoDasMarcacoes("marcacoes_cifradas"));
            tabela.HasCheckConstraint("ck_pareceres_da_banca_comprovantes",
                "cardinality(comprovantes_conferidos) >= 1 AND array_position(comprovantes_conferidos, NULL) IS NULL");
        });
        builder.HasKey(p => p.Id);
    }

    private static void ConfigurarIdentificadores(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.Property(p => p.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do parecer.");
        builder.Property(p => p.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação a que o parecer pertence.");
        builder.Property(p => p.AtribuicaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição pela qual quem assina tinha o cadastro, vazia no parecer final de votação.");
        builder.Property(p => p.DesignacaoId).HasComment("Designação de quem assina o parecer.");
        builder.Property(p => p.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem do parecer entre os da mesma avaliação, começando em 1.");
        builder.Property(p => p.ParecerSubstituidoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Parecer da mesma avaliação que este substitui, vazio no primeiro.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.Property(p => p.RegistradoPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem assina o parecer.");
        builder.Property(p => p.RegistradoPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem assina o parecer.");
        builder.Property(p => p.RegistradoEm).HasComment("Instante em que o parecer foi registrado.");
    }

    private static void ConfigurarComprovantes(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.Ignore(p => p.ComprovantesConferidos);
        builder.Property<List<Guid>>("_comprovantesConferidos").HasColumnName("comprovantes_conferidos").HasColumnType("uuid[]")
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Comprovantes de todos os envios que quem assina leu, inclusive os que não têm documento a decidir.");
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.Property(p => p.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Resultado, motivo, texto e itens do edital do cadastro inteiro, guardados cifrados.");
        builder.Navigation(p => p.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurarMarcacoes(EntityTypeBuilder<ParecerDaBanca> builder) =>
        builder.Property(p => p.Marcacoes).HasColumnName("marcacoes_cifradas").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDasMarcacoes.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Chave e resposta de cada item da lista de conferência da banca, guardadas cifradas.");

    // A chave composta impede que alguém assine por uma atribuição de outra avaliação ou de outra pessoa.
    private static void ConfigurarAtribuicao(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.HasAlternateKey(p => new { p.Id, p.AvaliacaoId, p.DesignacaoId }).HasName("uq_pareceres_da_banca_avaliacao_designacao");
        builder.HasOne<AtribuicaoDaAvaliacao>().WithMany().HasForeignKey(p => new { p.AtribuicaoId, p.AvaliacaoId, p.DesignacaoId })
            .HasPrincipalKey(a => new { a.Id, a.AvaliacaoId, a.DesignacaoId })
            .HasConstraintName("fk_pareceres_da_banca_atribuicao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.AtribuicaoId, p.AvaliacaoId, p.DesignacaoId }).HasDatabaseName("ix_pareceres_da_banca_atribuicao");
    }

    // A votação é da própria avaliação. Não é única: corrigir o texto registra outro parecer da mesma votação.
    private static void ConfigurarVotacao(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.Property(p => p.VotacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Votação encerrada que decidiu o cadastro, vazia no parecer do ato individual.");
        builder.HasOne<VotacaoDaAvaliacao>().WithMany().HasForeignKey(p => new { p.VotacaoId, p.AvaliacaoId })
            .HasPrincipalKey(v => new { v.Id, v.AvaliacaoId })
            .HasConstraintName("fk_pareceres_da_banca_votacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.VotacaoId, p.AvaliacaoId }).HasDatabaseName("ix_pareceres_da_banca_votacao");
        // No parecer de votação a chave pela atribuição não confere nada: a designação de quem assina é conferida à parte.
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(p => p.DesignacaoId)
            .HasConstraintName("fk_pareceres_da_banca_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.DesignacaoId).HasDatabaseName("ix_pareceres_da_banca_designacao");
    }

    private static void ConfigurarSubstituicao(EntityTypeBuilder<ParecerDaBanca> builder)
    {
        builder.HasAlternateKey(p => new { p.Id, p.AvaliacaoId }).HasName("uq_pareceres_da_banca_avaliacao");
        builder.HasOne<ParecerDaBanca>().WithMany().HasForeignKey(p => new { p.ParecerSubstituidoId, p.AvaliacaoId })
            .HasPrincipalKey(p => new { p.Id, p.AvaliacaoId })
            .HasConstraintName("fk_pareceres_da_banca_substituido").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ParecerSubstituidoId, p.AvaliacaoId }).IsUnique().HasFilter("parecer_substituido_id IS NOT NULL")
            .HasDatabaseName("ux_pareceres_da_banca_substituido");
        builder.HasIndex(p => new { p.AvaliacaoId, p.Numero }).IsUnique().HasDatabaseName("ux_pareceres_da_banca_avaliacao_numero");
    }
}
