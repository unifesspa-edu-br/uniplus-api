namespace Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Configurations;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ConvocacaoConfiguration : IEntityTypeConfiguration<Convocacao>
{
    private const int CodigoDeContratoMaxLength = 30;
    private const string IndiceProtocolo = "ux_convocacoes_protocolo";

    public void Configure(EntityTypeBuilder<Convocacao> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);

        ConfigurarTabela(builder);
        ComentarColunas(builder);
        builder.HasKey(c => c.Id);

        ConfigurarProtocolo(builder);
        ConfigurarSituacao(builder);
        ConfigurarTipo(builder);
        builder.Property(c => c.Posicao).IsRequired();
        ConfigurarUnicidadeDaInscricao(builder);
        ConfigurarBuscaPelaInscricao(builder);
        ConfigurarGrupoDeVagasDeOrigem(builder);
    }

    private static void ConfigurarSituacao(EntityTypeBuilder<Convocacao> builder) =>
        builder.Property(c => c.Status)
            .HasMaxLength(CodigoDeContratoMaxLength)
            .HasComment("Situação da convocação.")
            .IsRequired();

    private static void ConfigurarTipo(EntityTypeBuilder<Convocacao> builder) =>
        builder.Property(c => c.Tipo)
            .HasMaxLength(CodigoDeContratoMaxLength)
            .HasComment("Para que a pessoa foi convocada: vaga ou cadastro de reserva.")
            .IsRequired();

    private static void ConfigurarUnicidadeDaInscricao(EntityTypeBuilder<Convocacao> builder) =>
        builder.HasIndex(c => new { c.ChamadaId, c.InscricaoId }).IsUnique()
            .HasDatabaseName("ux_convocacoes_chamada_inscricao").HasFilter("is_deleted = false");

    /// <summary>As convocações de uma pessoa se leem pela inscrição, sem a chamada.</summary>
    private static void ConfigurarBuscaPelaInscricao(EntityTypeBuilder<Convocacao> builder) =>
        builder.HasIndex(c => c.InscricaoId).HasDatabaseName("ix_convocacoes_inscricao");

    private static void ConfigurarProtocolo(EntityTypeBuilder<Convocacao> builder)
    {
        builder.OwnsOne(c => c.Protocolo, protocolo =>
        {
            protocolo.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
            protocolo.Property(p => p.Valor).HasColumnName("protocolo").HasMaxLength(50).HasComment("Identificador atribuído à convocação para acompanhamento.").IsRequired();
            protocolo.HasIndex(p => p.Valor).IsUnique().HasDatabaseName(IndiceProtocolo);
        });
    }

    private static void ConfigurarGrupoDeVagasDeOrigem(EntityTypeBuilder<Convocacao> builder)
    {
        builder.OwnsOne(c => c.GrupoDeVagasDeOrigem, grupo =>
        {
            grupo.ClassificaPorPadrao(ClassificacaoDeProtecao.Pessoal);
            grupo.Property(g => g.OfertaCursoOrigemId).HasColumnName("oferta_curso_origem_id")
                .HasComment("Identificador da oferta de curso em que a pessoa foi convocada.");
            grupo.OwnsOne(g => g.Oferta, oferta => CopiaDaOfertaDeCursoOwnedConfiguration.Configure(
                oferta, "da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação", ClassificacaoDeProtecao.Pessoal));
            grupo.Navigation(g => g.Oferta).IsRequired();
            grupo.OwnsOne(g => g.Modalidade, ConfigurarModalidade);
            grupo.Navigation(g => g.Modalidade).IsRequired();
        });
        builder.Navigation(c => c.GrupoDeVagasDeOrigem).IsRequired();
    }

    private static void ConfigurarModalidade(OwnedNavigationBuilder<GrupoDeVagasDeOrigem, ModalidadeDaConvocacao> modalidade)
    {
        modalidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        modalidade.Property(m => m.Codigo).HasColumnName("modalidade_codigo").HasMaxLength(ModalidadeDaConvocacao.TamanhoMaximoDoCodigo)
            .HasComment("Código da modalidade do grupo de origem.").IsRequired();
        modalidade.Property(m => m.Nome).HasColumnName("modalidade_nome").HasMaxLength(ModalidadeDaConvocacao.TamanhoMaximoDoNome)
            .HasComment("Nome da modalidade do grupo de origem.").IsRequired();
    }

    private static void ConfigurarTabela(EntityTypeBuilder<Convocacao> builder)
    {
        builder.ToTable("convocacoes", static tabela =>
        {
            tabela.HasComment("Convocações de candidatos para chamadas.");
            tabela.HasCheckConstraint("ck_convocacoes_status", $"status IN ({SqlDosCodigosDeContrato.Lista<StatusConvocacao>()})");
            tabela.HasCheckConstraint("ck_convocacoes_tipo", $"tipo IN ({SqlDosCodigosDeContrato.Lista<TipoDaConvocacao>()})");
            CopiaDaOfertaDeCursoOwnedConfiguration.ConfigurarRestricao(tabela, "convocacoes");
        });
    }

    private static void ComentarColunas(EntityTypeBuilder<Convocacao> builder)
    {
        builder.Property(c => c.Id).HasComment("Identificador do registro.");
        builder.Property(c => c.ChamadaId).HasComment("Identificador da chamada.");
        builder.Property(c => c.InscricaoId).HasComment("Identificador da inscrição.");
        builder.Property(c => c.DataManifestacao).HasComment("Instante da manifestação.");
        builder.Property(c => c.Posicao).HasComment("Posição na chamada.");
    }
}
