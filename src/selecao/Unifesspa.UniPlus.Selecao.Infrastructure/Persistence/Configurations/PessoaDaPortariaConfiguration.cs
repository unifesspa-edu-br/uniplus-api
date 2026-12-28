namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PessoaDaPortariaConfiguration : IEntityTypeConfiguration<PessoaDaPortaria>
{
    public void Configure(EntityTypeBuilder<PessoaDaPortaria> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("pessoas_da_portaria", tabela =>
        {
            tabela.HasComment("Pessoas que constam em cada portaria de designação.");
            tabela.HasCheckConstraint("ck_pessoas_da_portaria_retirada",
                "(retirada_em IS NULL) = (retirada_por_emissor IS NULL) AND (retirada_em IS NULL) = (retirada_por_conta_id IS NULL)");
        });
        ConfigurarPropriedades(builder);
        ConfigurarAutorias(builder);
        ConfigurarPessoa(builder);
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<PessoaDaPortaria> builder)
    {
        builder.HasKey(pessoa => pessoa.Id);
        builder.Property(pessoa => pessoa.Id).ValueGeneratedNever().HasComment("Identifica a pessoa na portaria.");
        builder.Property(pessoa => pessoa.PortariaId).HasComment("Portaria em que a pessoa consta.");
        builder.Property(pessoa => pessoa.ProcessoSeletivoId).HasComment("Processo seletivo da portaria.");
        builder.Property(pessoa => pessoa.TermoId).HasComment("Termo de confidencialidade da pessoa.");
        builder.Property(pessoa => pessoa.AnaliseId).HasColumnName("banca_de_inclusao_id").HasComment("Análise pela qual a unidade incluiu a pessoa.");
        builder.Property(pessoa => pessoa.IncluidaEm).HasComment("Data e hora da inclusão.");
        builder.Property(pessoa => pessoa.RetiradaEm).HasComment("Data e hora da retirada, quando houver.");
        builder.Property(pessoa => pessoa.CreatedAt).HasComment("Data e hora de criação.");
        builder.Property(pessoa => pessoa.UpdatedAt).HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasIndex(pessoa => pessoa.TermoId).HasDatabaseName("ix_pessoas_da_portaria_termo");
    }

    private static void ConfigurarAutorias(EntityTypeBuilder<PessoaDaPortaria> builder)
    {
        builder.Property(pessoa => pessoa.IncluidaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem incluiu.");
        builder.Property(pessoa => pessoa.IncluidaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem incluiu.");
        builder.Property(pessoa => pessoa.RetiradaPorEmissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem retirou.");
        builder.Property(pessoa => pessoa.RetiradaPorContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem retirou.");
    }

    private static void ConfigurarPessoa(EntityTypeBuilder<PessoaDaPortaria> builder)
    {
        builder.OwnsOne(item => item.Pessoa, pessoa =>
        {
            pessoa.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            pessoa.Property(item => item.Emissor).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_emissor").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Emissor da conta da pessoa.");
            pessoa.Property(item => item.ContaId).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_conta_id").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).IsRequired().HasComment("Conta da pessoa.");
            pessoa.Property(item => item.Nome).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasColumnName("pessoa_nome").HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Nome da pessoa no momento da inclusão.");
        });
        builder.Navigation(item => item.Pessoa).IsRequired();
    }
}
