namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDosParametrosDaEntrevistaConfiguration : IEntityTypeConfiguration<DefinicaoDosParametrosDaEntrevista>
{
    public void Configure(EntityTypeBuilder<DefinicaoDosParametrosDaEntrevista> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("parametros_da_entrevista", static tabela =>
        {
            tabela.HasComment("Definições, pela unidade, dos parâmetros das entrevistas de uma análise; vale a de maior número, e nenhuma é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_parametros_da_entrevista_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_parametros_da_entrevista_duracao", "duracao_em_minutos >= 1");
            tabela.HasCheckConstraint("ck_parametros_da_entrevista_tolerancia_da_pessoa_candidata", "tolerancia_de_atraso_da_pessoa_candidata_em_minutos >= 0");
            tabela.HasCheckConstraint("ck_parametros_da_entrevista_tolerancia_da_banca", "tolerancia_de_atraso_da_banca_em_minutos >= 0");
            tabela.HasCheckConstraint("ck_parametros_da_entrevista_antecedencia", "antecedencia_minima_de_aviso_em_horas >= 0");
        });
        builder.HasKey(definicao => definicao.Id);
        builder.Ignore(definicao => definicao.Parametros);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculoEIndices(builder);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<DefinicaoDosParametrosDaEntrevista> builder)
    {
        builder.Property(definicao => definicao.Id).ValueGeneratedNever().HasComment("Identificador da definição.");
        builder.Property(definicao => definicao.ProcessoSeletivoId).HasComment("Processo seletivo a que a análise pertence.");
        builder.Property(definicao => definicao.BancaId).HasComment("Primeira banca que o edital declara para a análise, que a identifica.");
        builder.Property(definicao => definicao.Numero).HasComment("Ordem da definição entre as da mesma análise, a partir de 1.");
        builder.Property(definicao => definicao.DuracaoEmMinutos).HasComment("Duração de cada entrevista, em minutos.");
        builder.Property(definicao => definicao.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos)
            .HasComment("Atraso tolerado da pessoa candidata, em minutos, quando a unidade definiu.");
        builder.Property(definicao => definicao.ToleranciaDeAtrasoDaBancaEmMinutos)
            .HasComment("Atraso tolerado da banca, em minutos, quando a unidade definiu.");
        builder.Property(definicao => definicao.AntecedenciaMinimaDeAvisoEmHoras)
            .HasComment("Antecedência mínima do aviso da entrevista, em horas inteiras, quando a unidade definiu.");
        builder.Property(definicao => definicao.DiscussaoGravada)
            .HasComment("Escolha da unidade sobre a gravação da discussão; sem escolha, a discussão é gravada.");
        builder.Property(definicao => definicao.DefinidaEm).HasComment("Data e hora da definição.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<DefinicaoDosParametrosDaEntrevista> builder)
    {
        builder.Property(definicao => definicao.DefinidaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta de quem definiu.");
        builder.Property(definicao => definicao.DefinidaPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome de quem definiu, no momento da definição, quando informado.");
    }

    private static void ConfigurarVinculoEIndices(EntityTypeBuilder<DefinicaoDosParametrosDaEntrevista> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_parametros_da_entrevista_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.Numero }).IsUnique().HasDatabaseName("ux_parametros_da_entrevista_banca_numero");
        builder.HasIndex(definicao => new { definicao.BancaId, definicao.ProcessoSeletivoId }).HasDatabaseName("ix_parametros_da_entrevista_banca_processo");
    }
}
