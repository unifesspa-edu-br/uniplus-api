namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlteracaoDaBancaConfiguration : IEntityTypeConfiguration<AlteracaoDaBanca>
{
    public void Configure(EntityTypeBuilder<AlteracaoDaBanca> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("alteracoes_da_banca", static tabela =>
        {
            tabela.HasComment("Mudanças que a unidade fez no cadastro de cada banca, uma linha por dado mudado; nenhuma é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_alteracoes_da_banca_dado", $"dado IN ({SqlDosCodigosDeContrato.Lista<DadoDaBanca>()})");
            tabela.HasCheckConstraint("ck_alteracoes_da_banca_mudanca", "valor_anterior IS DISTINCT FROM valor_novo");
        });
        builder.HasKey(alteracao => alteracao.Id);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        builder.HasIndex(alteracao => new { alteracao.BancaId, alteracao.FeitaEm }).HasDatabaseName("ix_alteracoes_da_banca_banca_feita_em");
    }

    private static void ConfigurarColunas(EntityTypeBuilder<AlteracaoDaBanca> builder)
    {
        builder.Property(alteracao => alteracao.Id).ValueGeneratedNever().HasComment("Identificador da mudança.");
        builder.Property(alteracao => alteracao.BancaId).HasComment("Banca cujo cadastro mudou.");
        builder.Property(alteracao => alteracao.Dado).HasComment("Dado do cadastro que mudou.");
        builder.Property(alteracao => alteracao.ValorAnterior).HasComment("Valor de antes da mudança, vazio quando o dado não estava informado.");
        builder.Property(alteracao => alteracao.ValorNovo).HasComment("Valor de depois da mudança, vazio quando a unidade retirou o dado.");
        builder.Property(alteracao => alteracao.FeitaEm).HasComment("Data e hora da mudança.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<AlteracaoDaBanca> builder)
    {
        builder.Property(alteracao => alteracao.FeitaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta de quem fez a mudança.");
        builder.Property(alteracao => alteracao.FeitaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta de quem fez a mudança.");
        builder.Property(alteracao => alteracao.FeitaPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome de quem fez a mudança, naquele momento, quando informado.");
    }
}
