namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VotoDaAvaliacaoConfiguration : IEntityTypeConfiguration<VotoDaAvaliacao>
{
    public void Configure(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPosicao(builder);
        ConfigurarLugar(builder);
        ConfigurarComprovantes(builder);
        ConfigurarConteudo(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<VotoDaAvaliacao> builder) =>
        builder.ToTable("votos_da_avaliacao", static tabela =>
        {
            tabela.HasComment("Registros de voto das bancas em cada avaliação. Só o último do lugar vale. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_votos_da_avaliacao_numeros",
                "numero_da_votacao >= 1 AND numero_na_votacao >= 1 AND numero_no_lugar >= 1");
            tabela.HasCheckConstraint("ck_votos_da_avaliacao_funcao", $"funcao_do_voto IN ({SqlDosCodigosDeContrato.Lista<FuncaoNaBanca>()})");
            tabela.HasCheckConstraint("ck_votos_da_avaliacao_cifra",
                RestricaoDoTextoCifrado.Tamanho("conteudo_cifrado", TextoSensivelCifrado.TamanhoMaximoEmBytes));
            tabela.HasCheckConstraint("ck_votos_da_avaliacao_marcacoes_cifra",
                RestricaoDoTextoCifrado.TamanhoDasMarcacoes("marcacoes_cifradas"));
            // Quem deixou o lugar não tem conteúdo nem comprovante; o voto tem os dois conteúdos e ao menos um comprovante.
            tabela.HasCheckConstraint("ck_votos_da_avaliacao_conteudo",
                "num_nonnulls(conteudo_cifrado, marcacoes_cifradas) = CASE WHEN cardinality(comprovantes_lidos) = 0 THEN 0 ELSE 2 END "
                + "AND array_position(comprovantes_lidos, NULL) IS NULL");
        });

    private static void ConfigurarPosicao(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.HasKey(voto => voto.Id);
        builder.Property(voto => voto.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador do registro de voto.");
        builder.Property(voto => voto.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Avaliação votada.");
        builder.Property(voto => voto.NumeroDaVotacao).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Votação da avaliação em que o voto foi dado, começando em 1.");
        builder.Property(voto => voto.NumeroNaVotacao).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem do registro entre os da mesma votação, começando em 1.");
        builder.HasIndex(voto => new { voto.AvaliacaoId, voto.NumeroDaVotacao, voto.NumeroNaVotacao }).IsUnique()
            .HasDatabaseName("ux_votos_da_avaliacao_numero");
    }

    private static void ConfigurarLugar(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.Property(voto => voto.LugarId).HasComment("Primeira designação do lugar da banca, que o identifica.");
        builder.Property(voto => voto.NumeroNoLugar).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem do registro entre os do mesmo lugar na votação, começando em 1.");
        builder.Property(voto => voto.DesignacaoDeQuemVotouId).HasComment("Designação de quem votou: a do titular ou a do suplente.");
        builder.Property(voto => voto.FuncaoDoVoto).HasMaxLength(20).HasComment("Função do lugar na banca.");
        builder.Ignore(voto => voto.Sentido);
        builder.HasIndex(voto => new { voto.AvaliacaoId, voto.NumeroDaVotacao, voto.LugarId, voto.NumeroNoLugar }).IsUnique()
            .HasDatabaseName("ux_votos_da_avaliacao_lugar");
    }

    private static void ConfigurarComprovantes(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.Ignore(voto => voto.ComprovantesLidos);
        builder.Property<List<Guid>>("_comprovantesLidos").HasColumnName("comprovantes_lidos").HasColumnType("uuid[]")
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Comprovantes dos envios que quem votou leu; vazio no registro de quem deixou o lugar.");
    }

    private static void ConfigurarConteudo(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.Property(voto => voto.Conteudo).HasColumnName("conteudo_cifrado").HasColumnType("bytea")
            .HasConversion(conteudo => conteudo!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Sentido e observação do voto, guardados cifrados; vazio no registro de quem deixou o lugar.");
        builder.Property(voto => voto.Marcacoes).HasColumnName("marcacoes_cifradas").HasColumnType("bytea")
            .HasConversion(conteudo => conteudo!.ParaBytes(), bytes => ConteudoCifradoDasMarcacoes.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Respostas de quem votou à lista de conferência, guardadas cifradas; vazio no registro de quem deixou o lugar.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.Property(voto => voto.RegistradoPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Emissor da conta de quem votou.");
        builder.Property(voto => voto.RegistradoPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .HasComment("Conta de quem votou.");
        builder.Property(voto => voto.RegistradoEm).HasComment("Instante do registro.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<VotoDaAvaliacao> builder)
    {
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(voto => voto.AvaliacaoId)
            .HasConstraintName("fk_votos_da_avaliacao_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(voto => voto.LugarId)
            .HasConstraintName("fk_votos_da_avaliacao_lugar").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DesignacaoNaBanca>().WithMany().HasForeignKey(voto => voto.DesignacaoDeQuemVotouId)
            .HasConstraintName("fk_votos_da_avaliacao_designacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(voto => voto.LugarId).HasDatabaseName("ix_votos_da_avaliacao_lugar");
        builder.HasIndex(voto => voto.DesignacaoDeQuemVotouId).HasDatabaseName("ix_votos_da_avaliacao_designacao");
    }
}
