namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhaDaListaDeConferenciaConfiguration : IEntityTypeConfiguration<EscolhaDaListaDeConferencia>
{
    public void Configure(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        ConfigurarTabela(builder);
        ConfigurarColunas(builder);
        ConfigurarAutoria(builder);
        ConfigurarVinculoEIndices(builder);
        ConfigurarItens(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        builder.ToTable("escolhas_de_lista_conferencia", tabela =>
        {
            tabela.HasComment("Escolhas, pela unidade, da lista de conferência de cada análise; vale a de maior número, e nenhuma é alterada nem apagada.");
            tabela.HasCheckConstraint("ck_escolhas_de_lista_conferencia_numero", "numero >= 1");
        });
        builder.HasKey(escolha => escolha.Id);
    }

    private static void ConfigurarColunas(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        builder.Property(escolha => escolha.Id).ValueGeneratedNever().HasComment("Identificador da escolha.");
        builder.Property(escolha => escolha.ProcessoSeletivoId).HasComment("Processo seletivo a que a análise pertence.");
        builder.Property(escolha => escolha.BancaId).HasComment("Primeira banca que o edital declara para a análise, que a identifica.");
        builder.Property(escolha => escolha.Numero).HasComment("Ordem da escolha entre as da mesma análise, a partir de 1.");
        builder.Property(escolha => escolha.ListaId)
            .HasComment("Lista do cadastro que deu origem à cópia, sem chave estrangeira porque é de outro módulo.");
        builder.Property(escolha => escolha.ListaCodigo).HasMaxLength(EscolhaDaListaDeConferencia.CodigoDaListaMaxLength).IsRequired()
            .HasComment("Código da lista, no momento da escolha.");
        builder.Property(escolha => escolha.ListaNome).HasMaxLength(EscolhaDaListaDeConferencia.NomeDaListaMaxLength).IsRequired()
            .HasComment("Nome da lista, no momento da escolha.");
        builder.Property(escolha => escolha.EscolhidaEm).HasColumnType("timestamp with time zone").HasComment("Data e hora da escolha.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        builder.Property(escolha => escolha.EscolhidaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta de quem escolheu.");
        builder.Property(escolha => escolha.EscolhidaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta de quem escolheu.");
        builder.Property(escolha => escolha.EscolhidaPorNome).ClassificaComo(ClassificacaoDeProtecao.Pessoal)
            .HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome de quem escolheu, no momento da escolha, quando informado.");
    }

    private static void ConfigurarVinculoEIndices(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        builder.HasOne<IdentidadeDaBanca>().WithMany().HasForeignKey(escolha => new { escolha.BancaId, escolha.ProcessoSeletivoId })
            .HasPrincipalKey(banca => new { banca.Id, banca.ProcessoSeletivoId })
            .HasConstraintName("fk_escolhas_de_lista_conferencia_banca").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(escolha => new { escolha.BancaId, escolha.Numero }).IsUnique()
            .HasDatabaseName("ux_escolhas_de_lista_conferencia_banca_numero");
        builder.HasIndex(escolha => new { escolha.BancaId, escolha.ProcessoSeletivoId })
            .HasDatabaseName("ix_escolhas_de_lista_conferencia_banca_processo");
    }

    private static void ConfigurarItens(EntityTypeBuilder<EscolhaDaListaDeConferencia> builder)
    {
        builder.HasMany(escolha => escolha.Itens).WithOne().HasForeignKey(item => item.EscolhaId)
            .HasConstraintName("fk_itens_da_escolha_de_lista_escolha").OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(escolha => escolha.Itens).HasField("_itens").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
