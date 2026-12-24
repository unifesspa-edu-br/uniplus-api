namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class VotacaoDaAvaliacaoConfiguration : IEntityTypeConfiguration<VotacaoDaAvaliacao>
{
    public void Configure(EntityTypeBuilder<VotacaoDaAvaliacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarPosicao(builder);
        ConfigurarResultado(builder);
        ConfigurarEncerramento(builder);
        ConfigurarVinculos(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<VotacaoDaAvaliacao> builder) =>
        builder.ToTable("votacoes_da_avaliacao", static tabela =>
        {
            tabela.HasComment("Votações encerradas das bancas em cada avaliação, com o resultado. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_votacoes_da_avaliacao_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_votacoes_da_avaliacao_cifra",
                RestricaoDoTextoCifrado.Tamanho("resultado_cifrado", TextoSensivelCifrado.TamanhoMaximoEmBytes));
            tabela.HasCheckConstraint("ck_votacoes_da_avaliacao_encerrada_por",
                "(encerrada_por_emissor IS NULL) = (encerrada_por_conta_id IS NULL)");
        });

    private static void ConfigurarPosicao(EntityTypeBuilder<VotacaoDaAvaliacao> builder)
    {
        builder.HasKey(votacao => votacao.Id);
        builder.Property(votacao => votacao.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Identificador da votação encerrada.");
        builder.Property(votacao => votacao.AvaliacaoId).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Avaliação votada.");
        builder.Property(votacao => votacao.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno)
            .HasComment("Ordem da votação entre as da avaliação, começando em 1.");
        builder.HasAlternateKey(votacao => new { votacao.Id, votacao.AvaliacaoId })
            .HasName("uq_votacoes_da_avaliacao_avaliacao");
        builder.HasIndex(votacao => new { votacao.AvaliacaoId, votacao.Numero }).IsUnique()
            .HasDatabaseName("ux_votacoes_da_avaliacao_numero");
    }

    private static void ConfigurarResultado(EntityTypeBuilder<VotacaoDaAvaliacao> builder)
    {
        builder.Ignore(votacao => votacao.Resultado);
        builder.Ignore(votacao => votacao.AbreNovaVotacao);
        builder.Property(votacao => votacao.ResultadoCifrado).HasColumnName("resultado_cifrado").HasColumnType("bytea")
            .HasConversion(resultado => resultado!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Sentido, forma e contagem dos votos, ou a falta de maioria, guardados cifrados.");
    }

    private static void ConfigurarEncerramento(EntityTypeBuilder<VotacaoDaAvaliacao> builder)
    {
        builder.Property(votacao => votacao.EncerradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem encerrou; vazio quando o último voto encerrou a votação.");
        builder.Property(votacao => votacao.EncerradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem encerrou; vazia quando o último voto encerrou a votação.");
        builder.Property(votacao => votacao.EncerradaEm).HasComment("Instante do encerramento.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<VotacaoDaAvaliacao> builder)
    {
        builder.HasOne<AvaliacaoDaConvocacao>().WithMany().HasForeignKey(votacao => votacao.AvaliacaoId)
            .HasConstraintName("fk_votacoes_da_avaliacao_avaliacao").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(votacao => votacao.Integrantes).WithOne().HasForeignKey(integrante => integrante.VotacaoId)
            .HasConstraintName("fk_integrantes_da_votacao_votacao").OnDelete(DeleteBehavior.Restrict);
    }
}
