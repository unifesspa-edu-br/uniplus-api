namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoDaPreAnaliseConfiguration : IEntityTypeConfiguration<ConclusaoDaPreAnalise>
{
    public void Configure(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificadores(builder);
        ConfigurarAutoria(builder);
        ConfigurarConteudo(builder);
        ConfigurarAtribuicao(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        builder.ToTable("conclusoes_da_pre_analise", static tabela =>
        {
            tabela.HasComment("Conclusões da pré-análise de cada cadastro. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_conclusoes_da_pre_analise_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_conclusoes_da_pre_analise_comprovantes",
                "cardinality(comprovantes_conferidos) >= 1 AND array_position(comprovantes_conferidos, NULL) IS NULL");
            tabela.HasCheckConstraint("ck_conclusoes_da_pre_analise_marcacoes_cifra",
                RestricaoDoTextoCifrado.TamanhoDasMarcacoes("marcacoes_cifradas"));
            tabela.HasCheckConstraint("ck_conclusoes_da_pre_analise_parecer_cifra",
                RestricaoDoTextoCifrado.NaoVazio("parecer_preliminar_cifrado"));
        });
        builder.HasKey(c => c.Id);
    }

    private static void ConfigurarIdentificadores(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        builder.Property(c => c.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da conclusão.");
        builder.Property(c => c.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação concluída.");
        builder.Property(c => c.AtribuicaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Atribuição pela qual quem concluiu tinha o cadastro.");
        builder.Property(c => c.DesignacaoId).HasComment("Designação de quem concluiu.");
        builder.Property(c => c.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem da conclusão entre as da mesma avaliação, começando em 1.");
        builder.HasIndex(c => new { c.AvaliacaoId, c.Numero }).IsUnique().HasDatabaseName("ux_conclusoes_da_pre_analise_numero");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        builder.Property(c => c.RegistradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem concluiu.");
        builder.Property(c => c.RegistradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem concluiu.");
        builder.Property(c => c.ConcluidaEm).HasComment("Instante da conclusão, em que os pedidos chegaram à pessoa.");
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        builder.Ignore(c => c.ComprovantesConferidos);
        builder.Property<List<Guid>>("_comprovantesConferidos").HasColumnName("comprovantes_conferidos").HasColumnType("uuid[]")
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Comprovantes dos envios que estavam à vista de quem concluiu.");
        builder.Property(c => c.Marcacoes).HasColumnName("marcacoes_cifradas").HasColumnType("bytea").IsRequired()
            .HasConversion(conteudo => conteudo.ParaBytes(), bytes => ConteudoCifradoDasMarcacoes.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Chave e resposta de cada item da lista de conferência da banca, guardadas cifradas.");
        builder.Property(c => c.ParecerPreliminar).HasColumnName("parecer_preliminar_cifrado").HasColumnType("bytea")
            .HasConversion(conteudo => conteudo!.ParaBytes(), bytes => ConteudoCifradoDoParecer.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Motivo e texto do parecer preliminar, que não decide, guardados cifrados; vazio quando não houve.");
        builder.Navigation(c => c.Pedidos).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Documentos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    // A chave composta impede que alguém conclua por uma atribuição de outra avaliação ou de outra pessoa.
    private static void ConfigurarAtribuicao(EntityTypeBuilder<ConclusaoDaPreAnalise> builder)
    {
        builder.HasOne<AtribuicaoDaAvaliacao>().WithMany().HasForeignKey(c => new { c.AtribuicaoId, c.AvaliacaoId, c.DesignacaoId })
            .HasPrincipalKey(a => new { a.Id, a.AvaliacaoId, a.DesignacaoId })
            .HasConstraintName("fk_conclusoes_da_pre_analise_atribuicao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.AtribuicaoId, c.AvaliacaoId, c.DesignacaoId })
            .HasDatabaseName("ix_conclusoes_da_pre_analise_atribuicao");
    }
}
