namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

internal sealed class TipoFaseConfiguration : IEntityTypeConfiguration<TipoFase>
{
    private const int CodigoMaxLength = 60;
    private const int NomeMaxLength = 200;
    private const int DescricaoMaxLength = 300;
    private const int CodigoDeContratoMaxLength = 30;
    private const int BaseLegalMaxLength = 500;
    private const int UnidadeSiglaMaxLength = 50;
    private const int UnidadeNomeMaxLength = 250;
    private const int AuditUserMaxLength = 255;

    // Instante fixo do seed (HasData exige valor determinístico).
    private static readonly DateTimeOffset InstanteDoSeed = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<TipoFase> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        builder.ToTable("tipos_de_fase", ConfigurarChecks);
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).HasComment("Identificador do tipo de fase.");
        builder.Property(f => f.Codigo).HasComment("Código único do tipo de fase.");
        builder.Property(f => f.Nome).HasComment("Nome do tipo de fase.");
        builder.Property(f => f.Descricao).HasComment("Descrição do propósito da fase, quando informada.");
        builder.Property(f => f.BaseLegal).HasComment("Fundamento legal da fase, quando informado.");
        builder.Property(f => f.OrigemData).HasComment("Origem das datas.");
        builder.Property(f => f.UnidadeSugeridaOrigemId).HasComment("Identificador da unidade sugerida, quando houver.");
        builder.Property(f => f.UnidadeSugeridaSigla).HasComment("Sigla da unidade sugerida, quando houver.");
        builder.Property(f => f.UnidadeSugeridaNome).HasComment("Nome da unidade sugerida, quando houver.");
        ConfigurarIdentificacao(builder);
        ConfigurarSinalizadores(builder);
        ConfigurarOrigemDaData(builder);
        ConfigurarUnidadeSugerida(builder);
        ConfigurarAuditoria(builder);
        ConfigurarIndices(builder);
        builder.HasData(MaterializarSeed());
    }

    // Codigo é value object imutável — persistido por valor como varchar via
    // CodigoFaseValueConverter (reidratação falha de imediato se o código gravado for inválido). O CHECK de formato, o
    // CHECK de conjunto do vocabulário e o índice único parcial protegem a coluna.
    private static void ConfigurarIdentificacao(EntityTypeBuilder<TipoFase> builder)
    {
        builder.Property(f => f.Codigo)
            .HasConversion<CodigoFaseValueConverter>()
            .HasMaxLength(CodigoMaxLength)
            .IsRequired();

        builder.Property(f => f.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(f => f.Descricao).HasMaxLength(DescricaoMaxLength);
        builder.Property(f => f.BaseLegal).HasMaxLength(BaseLegalMaxLength);
    }

    private static void ConfigurarOrigemDaData(EntityTypeBuilder<TipoFase> builder)
    {
        builder.Property(f => f.OrigemData)
            .HasMaxLength(CodigoDeContratoMaxLength)
            .IsRequired();
    }

    // Cópia dos dados (ADR-0061) da unidade sugerida: o id sem FK e a cópia de sigla e nome,
    // que o domínio grava e lê juntos — nulos quando a fase não tem sugestão.
    private static void ConfigurarUnidadeSugerida(EntityTypeBuilder<TipoFase> builder)
    {
        builder.Property(f => f.UnidadeSugeridaOrigemId);
        builder.Property(f => f.UnidadeSugeridaSigla).HasMaxLength(UnidadeSiglaMaxLength);
        builder.Property(f => f.UnidadeSugeridaNome).HasMaxLength(UnidadeNomeMaxLength);
        builder.Ignore(f => f.UnidadeSugerida);
    }

    // Auditoria (IAuditableEntity)
    private static void ConfigurarAuditoria(EntityTypeBuilder<TipoFase> builder)
    {
        builder.Property(f => f.CreatedBy).HasMaxLength(AuditUserMaxLength);
        builder.Property(f => f.UpdatedBy).HasMaxLength(AuditUserMaxLength);
    }

    // Unicidade do código entre fases vivas (índice parcial) — uma fase viva por
    // código; soft-delete libera o slot para recriação.
    private static void ConfigurarIndices(EntityTypeBuilder<TipoFase> builder)
    {
        builder.HasIndex(f => f.Codigo)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.TipoFaseCodigoAtivos);
    }

    // Os sinalizadores são um valor da fase, gravado como as quatro colunas da própria linha (table
    // splitting): o domínio os lê e os confere juntos, e os CHECKs os cruzam com o código.
    private static void ConfigurarSinalizadores(EntityTypeBuilder<TipoFase> builder)
    {
        builder.OwnsOne(f => f.Sinalizadores, ConfigurarColunasDosSinalizadores);
        builder.Navigation(f => f.Sinalizadores).IsRequired();
    }

    private static void ConfigurarColunasDosSinalizadores(OwnedNavigationBuilder<TipoFase, SinalizadoresDaFase> sinalizadores)
    {
        sinalizadores.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
        sinalizadores.Property(s => s.AgrupaEtapas)
            .HasColumnName("agrupa_etapas").IsRequired().HasDefaultValue(false);
        sinalizadores.Property(s => s.PermitePedidoDeReenvio)
            .HasColumnName("permite_pedido_de_reenvio").IsRequired().HasDefaultValue(false);
        sinalizadores.Property(s => s.ColetaInscricao)
            .HasColumnName("coleta_inscricao").IsRequired().HasDefaultValue(false);
        sinalizadores.Property(s => s.ColetaSolicitacaoIsencao)
            .HasColumnName("coleta_solicitacao_isencao").IsRequired().HasDefaultValue(false);
        sinalizadores.Property(s => s.OrganizadaEmChamadas)
            .HasColumnName("organizada_em_chamadas").IsRequired().HasDefaultValue(false);
        sinalizadores.Property(s => s.AgrupaEtapas).HasComment("Indica se a fase agrupa etapas de avaliação.");
        sinalizadores.Property(s => s.PermitePedidoDeReenvio).HasComment("Indica se, nas fases deste tipo, quem analisa um documento pode pedir o reenvio dele.");
        sinalizadores.Property(s => s.ColetaInscricao).HasComment("Indica se a fase coleta inscrições.");
        sinalizadores.Property(s => s.ColetaSolicitacaoIsencao).HasComment("Indica se a fase coleta solicitações de isenção.");
        sinalizadores.Property(s => s.OrganizadaEmChamadas).HasComment("Indica se a fase se repete em chamadas; o edital exige nela ao menos um formulário obrigatório.");
        sinalizadores.HasData(SinalizadoresDoSeed());
    }

    private static IEnumerable<object> SinalizadoresDoSeed() =>
        TipoFaseSeed.Itens.Select(item => new
        {
            TipoFaseId = item.Id,
            item.AgrupaEtapas,
            item.PermitePedidoDeReenvio,
            item.ColetaInscricao,
            item.ColetaSolicitacaoIsencao,
            item.OrganizadaEmChamadas,
        });

    /// <summary>
    /// Projeta o seed (<see cref="TipoFaseSeed.Itens"/>) para linhas que o
    /// <c>HasData</c> congela como literais na migration inicial. O instante é fixo
    /// (as linhas não passam pelo <c>AuditableInterceptor</c>/<c>SoftDeleteInterceptor</c>),
    /// e <c>CreatedBy</c> fica nulo — a marca honesta de quem não tem autor a
    /// registrar, per ADR-0062 Emenda 2.
    /// </summary>
    /// <remarks>
    /// O <c>InsertData</c> da migration inicial só roda em banco vazio, onde nenhuma fase
    /// viva ocupa o código. O que a administração editou em uma fase existente é ato
    /// administrativo, com autor, e uma migration nova não sobrescreve essas alterações.
    /// Uma migration nova só grava o que é do sistema, localizando a linha pelo código
    /// (ADR-0170, Emenda 4), nunca como <c>UpdateData</c> gerado pelo EF sobre um banco em uso.
    /// </remarks>
    private static IEnumerable<object> MaterializarSeed() =>
        TipoFaseSeed.Itens.Select(item => new
        {
            item.Id,
            Codigo = CodigoFase.Criar(item.Codigo).Value!,
            item.Nome,
            item.Descricao,
            item.OrigemData,
            item.BaseLegal,
            CreatedAt = InstanteDoSeed,
            IsDeleted = false,
        });

    private static void ConfigurarChecks(TableBuilder<TipoFase> table)
    {
        table.HasComment("Tipos de fase disponíveis para organizar o cronograma de seleção.");
        ConfigurarChecksDoCodigoEDaOrigemDaData(table);
        ConfigurarChecksDosSinalizadoresDaAvaliacao(table);
        ConfigurarChecksDosSinalizadoresDaIsencao(table);
    }

    // Formato fechado do código (alinhado ao value object CodigoFase), domínio fechado das
    // tipos de fase e da origem da data, que tem dois valores (defesa em profundidade).
    private static void ConfigurarChecksDoCodigoEDaOrigemDaData(TableBuilder<TipoFase> table)
    {
        table.HasCheckConstraint(
            "ck_tipos_de_fase_codigo_formato",
            $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");

        table.HasCheckConstraint(
            "ck_tipos_de_fase_codigo_do_vocabulario",
            $"codigo IN ({SqlDosCodigosDeContrato.Lista(TipoFaseCatalogo.Codigos)})");

        table.HasCheckConstraint(
            "ck_tipos_de_fase_origem_data",
            $"origem_data IN ({SqlDosCodigosDeContrato.Lista<OrigemDataFase>()})");
    }

    // Coerência: agrupa_etapas verdadeiro apenas para a fase de avaliação.
    private static void ConfigurarChecksDosSinalizadoresDaAvaliacao(TableBuilder<TipoFase> table)
    {
        table.HasCheckConstraint(
            "ck_tipos_de_fase_agrupa_etapas",
            $"agrupa_etapas = false OR codigo = '{TipoFaseCatalogo.CodigoAvaliacao}'");
    }

    // Coerência: a marca de solicitação de isenção existe na fase de isenção, e só nela;
    // coletar inscrição e coletar solicitação de isenção são períodos distintos.
    private static void ConfigurarChecksDosSinalizadoresDaIsencao(TableBuilder<TipoFase> table)
    {
        table.HasCheckConstraint(
            "ck_tipos_de_fase_solicitacao_isencao",
            $"coleta_solicitacao_isencao = (codigo = '{TipoFaseCatalogo.CodigoSolicitacaoIsencao}')");

        table.HasCheckConstraint(
            "ck_tipos_de_fase_inscricao_e_isencao_exclusivas",
            "NOT (coleta_inscricao AND coleta_solicitacao_isencao)");
    }
}
