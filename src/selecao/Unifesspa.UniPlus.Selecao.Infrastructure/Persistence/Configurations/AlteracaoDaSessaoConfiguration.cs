namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlteracaoDaSessaoConfiguration : IEntityTypeConfiguration<AlteracaoDaSessao>
{
    public void Configure(EntityTypeBuilder<AlteracaoDaSessao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
        ConfigurarTabela(builder);
        ConfigurarSessao(builder);
        ConfigurarDadosAnteriores(builder);
        ConfigurarAutoria(builder);
    }

    private static void ConfigurarTabela(EntityTypeBuilder<AlteracaoDaSessao> builder)
    {
        builder.ToTable("alteracoes_da_sessao", static tabela =>
        {
            tabela.HasComment("Como cada sessão da banca estava antes de cada alteração. Só recebe inclusão.");
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_numero", "numero >= 1");
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_periodo", "termino_anterior > inicio_anterior");
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_autoria", "num_nonnulls(alterada_por_emissor, alterada_por_conta_id) IN (0, 2)");
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_link_da_entrevista",
                RestricaoDoTextoCifrado.TamanhoDoLink("link_da_entrevista_anterior_cifrado"));
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_link_da_discussao",
                RestricaoDoTextoCifrado.TamanhoDoLink("link_da_discussao_anterior_cifrado"));
            tabela.HasCheckConstraint("ck_alteracoes_da_sessao_motivo_cifra",
                RestricaoDoTextoCifrado.Tamanho("motivo_da_remarcacao_cifrado"));
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever().ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Identificador da alteração.");
    }

    private static void ConfigurarSessao(EntityTypeBuilder<AlteracaoDaSessao> builder)
    {
        builder.Property(a => a.SessaoId).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Sessão alterada.");
        builder.Property(a => a.Numero).ClassificaComo(ClassificacaoDeProtecao.Interno).HasComment("Posição entre as alterações da sessão, a partir de 1.");
        builder.HasOne<SessaoAgendada>().WithMany().HasForeignKey(a => a.SessaoId)
            .HasConstraintName("fk_alteracoes_da_sessao_sessao").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.SessaoId, a.Numero }).IsUnique().HasDatabaseName("ux_alteracoes_da_sessao_sessao_numero");
    }

    private static void ConfigurarDadosAnteriores(EntityTypeBuilder<AlteracaoDaSessao> builder)
    {
        builder.Property(a => a.InicioAnterior).HasComment("Início da sessão antes da alteração.");
        builder.Property(a => a.TerminoAnterior).HasComment("Término da sessão antes da alteração.");
        builder.Property(a => a.LocalAnterior).HasMaxLength(SessaoAgendada.ComprimentoMaximoDoLocal)
            .HasComment("Local da sessão presencial antes da alteração, vazio na videoconferência.");
        builder.Property(a => a.LinkDaEntrevistaAnterior).GuardaOLinkCifrado("link_da_entrevista_anterior_cifrado")
            .HasComment("Link da entrevista antes da alteração, guardado cifrado, vazio quando não havia.");
        builder.Property(a => a.LinkDaDiscussaoAnterior).GuardaOLinkCifrado("link_da_discussao_anterior_cifrado")
            .HasComment("Link da discussão antes da alteração, guardado cifrado, vazio quando não havia.");
        builder.Property(a => a.MotivoDaRemarcacao).HasColumnName("motivo_da_remarcacao_cifrado").HasColumnType("bytea")
            .HasConversion(texto => texto!.ParaBytes(), bytes => TextoSensivelCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Identificador)
            .HasComment("Motivo da remarcação com presença já registrada, guardado cifrado, vazio quando ninguém a tinha.");
    }

    private static void ConfigurarAutoria(EntityTypeBuilder<AlteracaoDaSessao> builder)
    {
        builder.Property(a => a.AlteradaPorEmissor).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Emissor da conta de quem alterou, vazio quando foi o sistema.");
        builder.Property(a => a.AlteradaPorContaId).HasMaxLength(PessoaDaBanca.MaximoDeCaracteres)
            .HasComment("Conta de quem alterou, vazia quando foi o sistema.");
        builder.Property(a => a.AlteradaEm).HasComment("Instante da alteração.");
    }
}
