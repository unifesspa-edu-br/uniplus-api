namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Converters;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class TipoDocumentoConfiguration
    : IEntityTypeConfiguration<TipoDocumento>
{
    private const int CodigoMaxLength = TamanhosMaximosDosDocumentos.CodigoDoTipo;
    private const int NomeMaxLength = TamanhosMaximosDosDocumentos.NomeDoTipo;
    private const int DescricaoMaxLength = 1000;
    // Acompanha o teto do código no cadastro de categorias (2 a 50): dimensionar
    // por baixo faria uma categoria legítima estourar o banco em vez de ser aceita.
    private const int CategoriaMaxLength = TamanhosMaximosDosDocumentos.CodigoDaCategoria;
    private const int FormatosAceitosMaxLength = 200;
    // Acompanha o teto do próprio código: o campo guarda o código de outro tipo.
    private const int TipoEquivalenteMaxLength = TamanhosMaximosDosDocumentos.CodigoDoTipo;

    public void Configure(EntityTypeBuilder<TipoDocumento> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        builder.ToTable(
            "tipos_de_documento",
            t =>
            {
                // Forma do código da categoria (UPPER_SNAKE iniciando por letra) — defesa
                // em profundidade contra insert cru. Restringe a forma, não o conjunto:
                // qualquer categoria que o cadastro aceite passa aqui, inclusive as que
                // ele venha a ganhar, e a que ele perder continua válida na linha antiga.
                t.HasCheckConstraint(
                    "ck_tipos_de_documento_categoria_formato",
                    $"categoria ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");

                // Forma do próprio código — defesa em profundidade do invariante de
                // domínio (CodigoTipoDocumento) contra insert cru. Sem ele, um valor
                // gravado por fora só apareceria como falha de reidratação, e aí toda
                // leitura da tabela estouraria por causa de uma única linha.
                t.HasCheckConstraint(
                    "ck_tipos_de_documento_codigo_formato",
                    $"codigo ~ '{FormatoDoCodigo.ExpressaoNoBanco}'");

                // Tipo equivalente é rótulo classificatório: nunca aponta para o próprio
                // código. Null-safe (a coluna é opcional). Case-sensitive, alinhado ao
                // guard de domínio (StringComparison.Ordinal).
                t.HasCheckConstraint(
                    "ck_tipos_de_documento_equivalente_diferente_codigo",
                    "tipo_equivalente IS NULL OR tipo_equivalente <> codigo");

                // Tamanho máximo (quando informado) é positivo — defesa em profundidade
                // do invariante de domínio contra inserts crus (espelha a proteção
                // numérica de pesos_por_area_do_enem). Null-safe (a coluna é opcional).
                t.HasCheckConstraint(
                    "ck_tipos_de_documento_tamanho_maximo_mb_positivo",
                    "tamanho_maximo_mb IS NULL OR tamanho_maximo_mb > 0");

                AprovacaoDaProtecaoOwnedConfiguration.ConfigurarChecks(t, "tipos_de_documento");
            });

        builder.HasKey(t => t.Id);

        // Codigo é value object — persistido por valor como varchar via
        // CodigoTipoDocumentoValueConverter (reidratação fail-fast).
        builder.Property(t => t.Codigo)
            .HasConversion<CodigoTipoDocumentoValueConverter>()
            .HasMaxLength(CodigoMaxLength)
            .IsRequired();
        builder.Property(t => t.Nome).HasMaxLength(NomeMaxLength).IsRequired();
        builder.Property(t => t.Descricao).HasMaxLength(DescricaoMaxLength);

        // Categoria é o código de uma CategoriaDocumento do cadastro, guardado como
        // texto sem chave estrangeira — referência classificatória, no molde de
        // PrecedenciaFase → TipoFase. Sem CHECK de domínio: o vocabulário deixou
        // de ser fechado em código, e quem responde pela existência é o handler.
        // O teto acompanha o do código no cadastro (CodigoCategoriaDocumento).
        builder.Property(t => t.Categoria)
            .HasMaxLength(CategoriaMaxLength)
            .IsRequired();

        builder.Property(t => t.FormatosAceitos).HasMaxLength(FormatosAceitosMaxLength);
        builder.Property(t => t.TamanhoMaximoMb);
        builder.Property(t => t.TipoEquivalente).HasMaxLength(TipoEquivalenteMaxLength);

        // Proteção do documento (ADR-0081, ADR-0136): obrigatória em todo tipo, como no dado.
        builder.Property(t => t.ClassificacaoProtecao)
            .HasMaxLength(CodigoDaClassificacaoDeProtecao.TamanhoMaximo)
            .IsRequired();
        builder.Property(t => t.FinalidadeTratamento).HasMaxLength(ProtecaoDeDados.FinalidadeMaxLength).IsRequired();
        builder.Property(t => t.HipoteseLegal)
            .HasMaxLength(40)
            .IsRequired();

        // Aprovação da proteção de dados (ADR-0153): table splitting em colunas protecao_*. Todo tipo
        // nasce pendente, o semeado inclusive.
        builder.OwnsOne(t => t.Aprovacao, aprovacao =>
        {
            AprovacaoDaProtecaoOwnedConfiguration.Configure(aprovacao);
            aprovacao.HasData(TipoDocumentoSeed.Itens.Select(item => new { TipoDocumentoId = item.Id, Situacao = SituacaoDaAprovacao.Pendente, Ciclo = CicloDaAprovacao.Primeiro, ManifestacaoDesfavoravelVigente = false, ManifestacoesNoCiclo = 0 }));
        });
        builder.Navigation(t => t.Aprovacao).IsRequired();

        // Concorrência otimista pela coluna de sistema xmin (como o dado): a decisão do Representante do controlador e
        // o aceite não gravam por cima de uma edição concorrente que devolveu o tipo a pendente com outra
        // classificação.
        builder.Property<uint>("Version").IsRowVersion();

        // Auditoria (IAuditableEntity)
        builder.Property(t => t.CreatedBy).HasMaxLength(255);
        builder.Property(t => t.UpdatedBy).HasMaxLength(255);

        // Unicidade do código entre tipos vivos (índice parcial) — um tipo vivo por
        // código; soft-delete libera o slot para recriação.
        builder.HasIndex(t => t.Codigo)
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName(RestricoesDoBanco.TipoDeDocumentoCodigoAtivos);

        // Índice de filtro por categoria na interface administrativa.
        builder.HasIndex(t => t.Categoria)
            .HasDatabaseName("ix_tipos_de_documento_categoria");

        builder.HasData(MaterializarSeed());
    }

    /// <summary>
    /// Projeta o seed (<see cref="TipoDocumentoSeed.Itens"/>) para linhas que o
    /// <c>HasData</c> congela como literais na migration inicial. O instante-âncora é fixo
    /// (as linhas não passam pelo <c>AuditableInterceptor</c>/<c>SoftDeleteInterceptor</c>);
    /// mudar o seed muda o modelo, e a migration inicial é gerada de novo.
    /// </summary>
    /// <remarks>
    /// O cadastro é administrado e semeado ao mesmo tempo, então as duas escritas
    /// disputam as mesmas linhas: editar um item desta lista faz o EF gerar um
    /// <c>UpdateData</c> que sobrescreve o que o administrador do cadastro tiver mudado no tipo
    /// semeado. É o mesmo trade-off já aceito em <c>CategoriaDocumentoConfiguration</c>
    /// e <c>PrecedenciaFaseConfiguration</c>, e o que faz o catálogo de tipos de documento existir desde a
    /// migração, sem ato operacional pós-deploy.
    /// </remarks>
    private static IEnumerable<object> MaterializarSeed()
    {
        // Instante-âncora fixo do seed (HasData exige valor determinístico).
        DateTimeOffset seedCriadoEm = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        return TipoDocumentoSeed.Itens.Select(item => new
        {
            item.Id,
            Codigo = CodigoTipoDocumento.Criar(item.Codigo).Value!,
            item.Nome,
            Descricao = (string?)null,
            item.Categoria,
            FormatosAceitos = (string?)null,
            TamanhoMaximoMb = (int?)null,
            item.TipoEquivalente,
            item.ClassificacaoProtecao,
            FinalidadeTratamento = TipoDocumentoSeed.FinalidadeTratamento,
            HipoteseLegal = TipoDocumentoSeed.HipoteseLegal,
            CreatedAt = seedCriadoEm,
            IsDeleted = false,
        });
    }
}
