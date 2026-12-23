namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class VotacaoDoJulgamentoConfiguration : IEntityTypeConfiguration<VotacaoDoJulgamento>
{
    public void Configure(EntityTypeBuilder<VotacaoDoJulgamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarResultado(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<VotacaoDoJulgamento> builder) =>
        builder.ToTable("votacoes_do_julgamento", static tabela =>
        {
            tabela.HasComment("Encerramento da votação de uma proposta, com o resultado apurado. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_votacoes_do_julgamento_contagem", "favoraveis >= 0 AND desfavoraveis >= 0");
            tabela.HasCheckConstraint("ck_votacoes_do_julgamento_ausentes", "ausentes >= 0");
            tabela.HasCheckConstraint("ck_votacoes_do_julgamento_sentido", $"sentido_apurado IN ({SqlDosCodigosDeContrato.Lista<SentidoDoMotivo>()})");
            tabela.HasCheckConstraint("ck_votacoes_do_julgamento_autoria", "num_nonnulls(encerrada_por_emissor, encerrada_por_conta_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_votacoes_do_julgamento_resultado",
                $"{ResultadoCifradoNoModelo.ConteudoComHmac} AND num_nonnulls(sentido_apurado, favoraveis, desfavoraveis) = CASE WHEN resultado_cifrado IS NULL THEN 3 ELSE 0 END");
        });

    private static void ConfigurarColunas(EntityTypeBuilder<VotacaoDoJulgamento> builder)
    {
        builder.HasKey(votacao => votacao.Id);
        builder.HasAlternateKey(votacao => new { votacao.Id, votacao.PropostaId }).HasName("uq_votacoes_do_julgamento_id_proposta");
        builder.Property(votacao => votacao.Id).ValueGeneratedNever().HasComment("Identificador da votação encerrada.");
        builder.Property(votacao => votacao.PropostaId).HasComment("Proposta votada.");
        builder.Property(votacao => votacao.Ausentes).HasComment("Quantidade de integrantes da banca que não votaram.");
        builder.HasIndex(votacao => votacao.PropostaId).IsUnique().HasDatabaseName(IJulgamentosDeRecurso.ChaveDaVotacaoDaProposta);
    }

    private static void ConfigurarResultado(EntityTypeBuilder<VotacaoDoJulgamento> builder)
    {
        builder.Property(votacao => votacao.SentidoApuradoEmClaro).HasColumnName("sentido_apurado").HasMaxLength(12)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Sentido apurado; nulo quando o resultado está cifrado.");
        builder.Property(votacao => votacao.FavoraveisEmClaro).HasColumnName("favoraveis")
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Quantidade de votos favoráveis; nulo quando o resultado está cifrado.");
        builder.Property(votacao => votacao.DesfavoraveisEmClaro).HasColumnName("desfavoraveis")
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Quantidade de votos desfavoráveis; nulo quando o resultado está cifrado.");
        builder.Ignore(votacao => votacao.SentidoApurado);
        builder.Ignore(votacao => votacao.Favoraveis);
        builder.Ignore(votacao => votacao.Desfavoraveis);
        ResultadoCifradoNoModelo.Configurar(builder, votacao => votacao.ResultadoCifrado, votacao => votacao.ResultadoHmac,
            "Sentido apurado e quantidade de votos em cada sentido, guardados cifrados; nulo quando estão em claro.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<VotacaoDoJulgamento> builder)
    {
        builder.Property(votacao => votacao.EncerradaEm).HasComment("Instante do encerramento.");
        builder.Property(votacao => votacao.EncerradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Emissor da conta de quem encerrou; nulo quando a votação se encerrou com o último voto.");
        builder.Property(votacao => votacao.EncerradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Conta de quem encerrou; nulo quando a votação se encerrou com o último voto.");
    }
}
