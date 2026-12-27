namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class DecisaoDeRecursoConfiguration : IEntityTypeConfiguration<DecisaoDeRecurso>
{
    public void Configure(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarResultado(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculos(builder);
        ConfigurarIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<DecisaoDeRecurso> builder) =>
        builder.ToTable("decisoes_de_recurso", static tabela =>
        {
            tabela.HasComment("Decisão que conclui o julgamento de um recurso. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_decisoes_de_recurso_justificativa",
                RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada", TextoSensivelCifrado.TamanhoMaximoEmBytes));
        });

    private static void ConfigurarColunas(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        builder.HasKey(decisao => decisao.Id);
        builder.Property(decisao => decisao.Id).ValueGeneratedNever().HasComment("Identificador da decisão.");
        builder.Property(decisao => decisao.JulgamentoId).HasComment("Julgamento que a decisão conclui.");
        builder.Property(decisao => decisao.PropostaId).HasComment("Proposta decidida.");
        builder.Property(decisao => decisao.VotacaoId).HasComment("Votação que apurou o sentido; nula quando uma só pessoa decide.");
        builder.Property(decisao => decisao.Justificativa).HasColumnName("justificativa_cifrada")
            .HasConversion(texto => texto.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .HasColumnType("bytea").IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Justificativa da decisão, guardada cifrada.");
    }

    private static void ConfigurarResultado(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        builder.Ignore(decisao => decisao.Sentido);
        builder.Ignore(decisao => decisao.MotivoId);
        builder.Ignore(decisao => decisao.AtoQueAtendeuId);
        builder.Ignore(decisao => decisao.ItensDoEdital);
        ResultadoCifradoNoModelo.Configurar(builder, decisao => decisao.ResultadoCifrado, decisao => decisao.ResultadoHmac,
            "Sentido e motivo da decisão, os itens do edital e, se houver, o ato que já atendeu o pedido, guardados cifrados.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        builder.Property(decisao => decisao.DecididaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Emissor da conta de quem decidiu.");
        builder.Property(decisao => decisao.DecididaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem decidiu.");
        builder.Property(decisao => decisao.DecididaEm).HasComment("Instante da decisão.");
        builder.Property(decisao => decisao.OrdemDeRegistro).UseIdentityAlwaysColumn().ValueGeneratedOnAdd()
            .HasComment("Ordem atribuída pelo banco ao registro da decisão.");
    }

    private static void ConfigurarVinculos(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        builder.HasOne<PropostaDoJulgamento>().WithMany().HasForeignKey(decisao => new { decisao.PropostaId, decisao.JulgamentoId })
            .HasPrincipalKey(proposta => new { proposta.Id, proposta.JulgamentoId })
            .HasConstraintName("fk_decisoes_de_recurso_proposta").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VotacaoDoJulgamento>().WithMany().HasForeignKey(decisao => new { decisao.VotacaoId, decisao.PropostaId })
            .HasPrincipalKey(votacao => new { votacao.Id, votacao.PropostaId })
            .HasConstraintName("fk_decisoes_de_recurso_votacao").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarIndices(EntityTypeBuilder<DecisaoDeRecurso> builder)
    {
        builder.HasIndex(decisao => decisao.OrdemDeRegistro).IsUnique().HasDatabaseName("ux_decisoes_de_recurso_ordem_de_registro");
        builder.HasIndex(decisao => decisao.JulgamentoId).IsUnique().HasDatabaseName(IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento);
        builder.HasIndex(decisao => new { decisao.PropostaId, decisao.JulgamentoId }).HasDatabaseName("ix_decisoes_de_recurso_proposta_julgamento");
        builder.HasIndex(decisao => new { decisao.VotacaoId, decisao.PropostaId }).HasDatabaseName("ix_decisoes_de_recurso_votacao_proposta");
    }
}
