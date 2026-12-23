namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed class PropostaDoJulgamentoConfiguration : IEntityTypeConfiguration<PropostaDoJulgamento>
{
    public void Configure(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarResultado(builder);
        ConfigurarAutoria(builder);
        ConfigurarPartes(builder);
        ConfigurarEncaminhamentoEIndices(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<PropostaDoJulgamento> builder) =>
        builder.ToTable("propostas_do_julgamento", static tabela =>
        {
            tabela.HasComment("Resultado que se propõe para o recurso e que a banca vota. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_propostas_do_julgamento_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_propostas_do_julgamento_resultado",
                $"{ResultadoCifradoNoModelo.ConteudoComHmac} AND num_nonnulls(item_melhora, resultado_cifrado) = 1");
        });

    private static void ConfigurarColunas(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        builder.HasKey(proposta => proposta.Id);
        builder.HasAlternateKey(proposta => new { proposta.Id, proposta.JulgamentoId }).HasName("uq_propostas_do_julgamento_id_julgamento");
        builder.Property(proposta => proposta.Id).ValueGeneratedNever().HasComment("Identificador da proposta.");
        builder.Property(proposta => proposta.JulgamentoId).HasComment("Julgamento a que a proposta pertence.");
        builder.Property(proposta => proposta.EncaminhamentoId).HasComment("Encaminhamento que valia quando a proposta foi registrada.");
        builder.Property(proposta => proposta.Numero).HasComment("Posição entre as propostas do julgamento, a partir de 1.");
    }

    private static void ConfigurarResultado(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        builder.Property(proposta => proposta.ItemMelhoraEmClaro).HasColumnName("item_melhora")
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasComment("Se a proposta melhora o que a pessoa contestou; nulo quando o resultado está cifrado.");
        builder.Ignore(proposta => proposta.ItemMelhora);
        ResultadoCifradoNoModelo.Configurar(builder, proposta => proposta.ResultadoCifrado, proposta => proposta.ResultadoHmac,
            "Se a proposta melhora o que a pessoa contestou, guardado cifrado; nulo quando está em claro.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        builder.Property(proposta => proposta.RegistradaPor).HasColumnName("registrada_por_conta").HasMaxLength(255).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem registrou a proposta.");
        builder.Property(proposta => proposta.RegistradaPorNome).HasMaxLength(255)
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Nome de quem registrou a proposta no momento do registro.");
        builder.Property(proposta => proposta.RegistradaEm).HasComment("Instante do registro da proposta.");
    }

    private static void ConfigurarPartes(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        builder.HasMany(proposta => proposta.Notas).WithOne().HasForeignKey(nota => nota.PropostaId)
            .HasConstraintName("fk_notas_da_proposta_proposta").OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(proposta => proposta.Votos).WithOne().HasForeignKey(voto => voto.PropostaId)
            .HasConstraintName("fk_votos_do_julgamento_proposta").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(proposta => proposta.Votacao).WithOne().HasForeignKey<VotacaoDoJulgamento>(votacao => votacao.PropostaId)
            .HasConstraintName("fk_votacoes_do_julgamento_proposta").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(proposta => proposta.Devolucao).WithOne().HasForeignKey<DevolucaoDaProposta>(devolucao => devolucao.PropostaId)
            .HasConstraintName("fk_devolucoes_da_proposta_proposta").OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurarEncaminhamentoEIndices(EntityTypeBuilder<PropostaDoJulgamento> builder)
    {
        builder.HasOne<EncaminhamentoDoRecurso>().WithMany().HasForeignKey(proposta => new { proposta.EncaminhamentoId, proposta.JulgamentoId })
            .HasPrincipalKey(encaminhamento => new { encaminhamento.Id, encaminhamento.JulgamentoId })
            .HasConstraintName("fk_propostas_do_julgamento_encaminhamento").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(proposta => new { proposta.JulgamentoId, proposta.Numero }).IsUnique()
            .HasDatabaseName(IJulgamentosDeRecurso.ChaveDoNumeroDaProposta);
        builder.HasIndex(proposta => new { proposta.EncaminhamentoId, proposta.JulgamentoId })
            .HasDatabaseName("ix_propostas_do_julgamento_encaminhamento");
    }
}
