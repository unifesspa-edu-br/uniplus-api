namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class ContatoParaPortariaConfiguration : IEntityTypeConfiguration<ContatoParaPortariaRecord>
{
    public void Configure(EntityTypeBuilder<ContatoParaPortariaRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("contatos_para_portarias", tabela =>
        {
            tabela.HasComment("Telefone e e-mail para falar com cada pessoa das portarias de um processo.");
            tabela.HasCheckConstraint("ck_contatos_para_portarias_telefone", RestricaoDoTextoCifrado.Tamanho("telefone_cifrado"));
            tabela.HasCheckConstraint("ck_contatos_para_portarias_email", RestricaoDoTextoCifrado.Tamanho("email_cifrado"));
            tabela.HasCheckConstraint("ck_contatos_para_portarias_email_institucional", RestricaoDoTextoCifrado.Tamanho("email_institucional_cifrado"));
        });
        ConfigurarPropriedades(builder);
    }

    private static void ConfigurarPropriedades(EntityTypeBuilder<ContatoParaPortariaRecord> builder)
    {
        builder.HasKey(contato => contato.Id);
        builder.Property(contato => contato.Id).ValueGeneratedNever().HasComment("Identifica o contato.");
        builder.Property(contato => contato.ProcessoSeletivoId).HasComment("Processo seletivo do contato.");
        builder.Property(contato => contato.Emissor).HasColumnName("pessoa_emissor").ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Emissor da conta da pessoa.");
        builder.Property(contato => contato.ContaId).HasColumnName("pessoa_conta_id").ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres).HasComment("Conta da pessoa.");
        builder.Property(contato => contato.TelefoneCifrado).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("Telefone de contato, cifrado.");
        builder.Property(contato => contato.EmailCifrado).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("E-mail de contato, cifrado.");
        builder.Property(contato => contato.EmailInstitucionalCifrado).ClassificaComo(ClassificacaoDeProtecao.Pessoal).HasComment("E-mail institucional para convites, cifrado.");
        builder.Property(contato => contato.CriadoEm).HasColumnName("created_at").HasComment("Data e hora de criação.");
        builder.Property(contato => contato.AtualizadoEm).HasColumnName("updated_at").HasComment("Data e hora da última atualização.");
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasOne<ProcessoSeletivo>().WithMany().HasForeignKey(contato => contato.ProcessoSeletivoId)
            .HasConstraintName("fk_contatos_para_portarias_processo").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(contato => new { contato.ProcessoSeletivoId, contato.Emissor, contato.ContaId }).IsUnique()
            .HasDatabaseName("ux_contatos_para_portarias_pessoa");
    }
}
