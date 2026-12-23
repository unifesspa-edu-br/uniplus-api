namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class DocumentoAPublicarNoModeloTests
{
    [Fact]
    public void Documento_SituacaoETagEMotivo_DeclaraContrato()
    {
        using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=localhost;Database=modelo;Username=x;Password=x").UseSnakeCaseNamingConvention().Options);
        IEntityType tipo = contexto.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(DocumentoAPublicar))!;
        tipo.FindProperty("Situacao")!.GetMaxLength().Should().Be(20);
        tipo.FindProperty("Situacao")!.IsNullable.Should().BeFalse();
        tipo.FindProperty("ETag")!.GetMaxLength().Should().Be(200);
        tipo.FindProperty("ETag")!.IsNullable.Should().BeTrue();
        tipo.FindProperty("MotivoDaRecusa")!.GetMaxLength().Should().Be(40);
        tipo.FindProperty("MotivoDaRecusa")!.IsNullable.Should().BeTrue();
        tipo.GetCheckConstraints().Single(c => c.Name == "ck_documentos_a_publicar_situacao").Sql.Should()
            .Be("situacao IN ('PENDENTE', 'CONFIRMADO', 'EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");
    }

    [Fact(DisplayName = "A fase é opcional, só acompanha documento de ato e não tem chave estrangeira")]
    public void Documento_Fase_DeclaraContrato()
    {
        using Contexto contexto = new(new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=localhost;Database=modelo;Username=x;Password=x").UseSnakeCaseNamingConvention().Options);
        IEntityType tipo = contexto.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(DocumentoAPublicar))!;
        IProperty fase = tipo.FindProperty("FaseId")!;

        fase.IsNullable.Should().BeTrue();
        fase.IsForeignKey().Should().BeFalse();
        tipo.GetCheckConstraints().Single(c => c.Name == "ck_documentos_a_publicar_fase").Sql.Should()
            .Be("fase_id IS NULL OR finalidade = 'DOCUMENTO_DE_ATO'");
    }

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new SelecaoContribuicao()];
    }
}
