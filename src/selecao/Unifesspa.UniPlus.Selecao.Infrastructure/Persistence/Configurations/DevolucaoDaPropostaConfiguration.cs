namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class DevolucaoDaPropostaConfiguration : IEntityTypeConfiguration<DevolucaoDaProposta>
{
    public void Configure(EntityTypeBuilder<DevolucaoDaProposta> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("devolucoes_da_proposta", static tabela =>
        {
            tabela.HasComment("Devolução de uma proposta para que se faça outra. A linha nunca é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_devolucoes_da_proposta_justificativa",
                RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada", TextoSensivelCifrado.TamanhoMaximoEmBytes));
        });
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<DevolucaoDaProposta> builder)
    {
        builder.HasKey(devolucao => devolucao.Id);
        builder.Property(devolucao => devolucao.Id).ValueGeneratedNever().HasComment("Identificador da devolução.");
        builder.Property(devolucao => devolucao.PropostaId).HasComment("Proposta devolvida.");
        builder.Property(devolucao => devolucao.Justificativa).HasColumnName("justificativa_cifrada")
            .HasConversion(texto => texto.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .HasColumnType("bytea").IsRequired().ClassificaComo(ClassificacaoDeProtecao.Sensivel)
            .HasComment("Justificativa da devolução, guardada cifrada.");
        builder.HasIndex(devolucao => devolucao.PropostaId).IsUnique().HasDatabaseName(IJulgamentosDeRecurso.ChaveDaDevolucaoDaProposta);
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DevolucaoDaProposta> builder)
    {
        builder.Property(devolucao => devolucao.DevolvidaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Emissor da conta de quem devolveu.");
        builder.Property(devolucao => devolucao.DevolvidaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Conta de quem devolveu.");
        builder.Property(devolucao => devolucao.DevolvidaEm).HasComment("Instante da devolução.");
    }
}
