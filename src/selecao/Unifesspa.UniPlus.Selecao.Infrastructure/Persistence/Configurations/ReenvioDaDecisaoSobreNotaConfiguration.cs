namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ReenvioDaDecisaoSobreNotaConfiguration : IEntityTypeConfiguration<ReenvioDaDecisaoSobreNota>
{
    public void Configure(EntityTypeBuilder<ReenvioDaDecisaoSobreNota> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarIdentificacao(builder);
        ConfigurarAutoriaEResultado(builder);
    }

    private static void ConfigurarIdentificacao(EntityTypeBuilder<ReenvioDaDecisaoSobreNota> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador do reenvio.");
        builder.Property(r => r.DecisaoId).HasComment("Decisão reenviada.");
        builder.HasOne<DecisaoDeRecurso>().WithMany().HasForeignKey(r => r.DecisaoId)
            .HasConstraintName("fk_reenvios_da_decisao_sobre_nota_decisao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.DecisaoId, r.ReenviadaEm }).HasDatabaseName("ix_reenvios_da_decisao_sobre_nota_decisao");
    }

    private static void ConfigurarAutoriaEResultado(EntityTypeBuilder<ReenvioDaDecisaoSobreNota> builder)
    {
        builder.Property(r => r.ReenviadaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta de quem reenviou.");
        builder.Property(r => r.ReenviadaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta de quem reenviou.");
        builder.Property(r => r.ReenviadaEm).HasComment("Instante do reenvio.");
        builder.Property(r => r.Resultado).HasMaxLength(32).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Resultado do reenvio.");
        builder.Property(r => r.Causa).HasMaxLength(32).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Causa de não aplicar a decisão.");
    }

    private static void ConfigurarTabela(EntityTypeBuilder<ReenvioDaDecisaoSobreNota> builder) =>
        builder.ToTable("reenvios_da_decisao_sobre_nota", tabela =>
        {
            tabela.HasComment("Reenvios de decisões de recurso e seus resultados. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_reenvios_da_decisao_sobre_nota_resultado", $"resultado IN ({SqlDosCodigosDeContrato.Lista<ResultadoDoReenvioDaDecisao>()})");
            tabela.HasCheckConstraint("ck_reenvios_da_decisao_sobre_nota_causa", $"causa IS NULL OR causa IN ({SqlDosCodigosDeContrato.Lista<CausaDaDecisaoPorAplicar>()})");
            tabela.HasCheckConstraint("ck_reenvios_da_decisao_sobre_nota_causa_resultado", "(resultado IN ('IMPEDIDA', 'FALHOU')) = (causa IS NOT NULL)");
        });
}
