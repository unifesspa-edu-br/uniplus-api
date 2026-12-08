namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed class ModelosDeDocumentoNoModeloTests
{
    private static readonly Lazy<IModel> Modelo = new(Montar);

    [Fact]
    public void Modelo_ColunasEConcorrencia_Mapeadas()
    {
        IEntityType tipo = Modelo.Value.FindEntityType(typeof(ModeloDeDocumento))!;
        tipo.GetTableName().Should().Be("modelos_documento");
        tipo.FindProperty("Nome")!.GetMaxLength().Should().Be(200);
        tipo.FindProperty("Descricao")!.GetMaxLength().Should().Be(1000);
        tipo.FindProperty("TipoDeDocumentoId")!.GetColumnName().Should().Be("tipo_documento_id");
        tipo.FindProperty("Version")!.IsConcurrencyToken.Should().BeTrue();
        ClassificacaoDeProtecaoNoModelo.Resolver(tipo.FindProperty("Nome")!).Should().Be(ClassificacaoDeProtecao.Publico);
        tipo.GetProperties().Where(p => p.Name != "Version").Should().OnlyContain(p => p.GetComment() != null);
        tipo.GetCheckConstraints().Select(c => c.Name).Should().Contain("ck_modelos_documento_situacao");
    }

    [Fact]
    public void Arquivo_RestricoesEIndices_Mapeados()
    {
        IEntityType tipo = Modelo.Value.FindEntityType(typeof(ArquivoDoModeloDeDocumento))!;
        tipo.GetTableName().Should().Be("arquivos_modelo_documento");
        tipo.FindProperty("ObjectKey")!.GetMaxLength().Should().Be(500);
        tipo.FindProperty("NomeArquivo")!.GetMaxLength().Should().Be(120);
        tipo.GetProperties().Should().OnlyContain(p => p.GetComment() != null);
        tipo.GetCheckConstraints().Select(c => c.Name).Should().BeEquivalentTo("ck_arquivos_modelo_documento_formato", "ck_arquivos_modelo_documento_situacao", "ck_arquivos_modelo_documento_retirado_com_data");
        IIndex indice = tipo.GetIndexes().Single(i => i.GetDatabaseName() == "ux_arquivos_modelo_documento_formato_ocupado");
        indice.IsUnique.Should().BeTrue();
        indice.GetFilter().Should().Be("situacao IN ('EM_VERIFICACAO','CONFIRMADO')");
        tipo.GetIndexes().Single(i => i.GetDatabaseName() == "ix_arquivos_modelo_documento_pendentes").GetFilter().Should().Be("situacao = 'PENDENTE'");
    }

    [Fact]
    public void Arquivo_SituacaoETagEMotivo_DeclaraContrato()
    {
        IEntityType tipo = Modelo.Value.FindEntityType(typeof(ArquivoDoModeloDeDocumento))!;
        tipo.FindProperty("Situacao")!.GetMaxLength().Should().Be(20);
        tipo.FindProperty("Situacao")!.IsNullable.Should().BeFalse();
        tipo.FindProperty("ETag")!.GetMaxLength().Should().Be(200);
        tipo.FindProperty("ETag")!.IsNullable.Should().BeTrue();
        tipo.FindProperty("MotivoDaRecusa")!.GetMaxLength().Should().Be(40);
        tipo.FindProperty("MotivoDaRecusa")!.IsNullable.Should().BeTrue();
        tipo.GetCheckConstraints().Single(c => c.Name == "ck_arquivos_modelo_documento_situacao").Sql.Should()
            .Be("situacao IN ('PENDENTE', 'CONFIRMADO', 'RETIRADO', 'EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");
    }

    [Fact]
    public void Permissao_ModelosDeDocumento_DeclaraContrato()
    {
        PermissaoConfiguracao permissao = PermissaoConfiguracao.ModelosDocumentoManter;
        ((int)permissao).Should().Be(31);
        permissao.Codigo.Should().Be("configuracao:modelos-documento:manter");
        permissao.Nome.Should().Be("Manter cadastro dos modelos de documento");
        ResourceTiposConfiguracao.ModeloDocumento.Should().Be("modelo-documento");
        permissao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Interno);
    }

    [Fact]
    public void TipoDeDocumento_NaoMapeiaEquivalencia()
    {
        IEntityType tipo = Modelo.Value.FindEntityType(typeof(TipoDocumento))!;
        tipo.FindProperty("TipoEquivalente").Should().BeNull();
        tipo.GetCheckConstraints().Select(c => c.Name).Should()
            .NotContain("ck_tipos_de_documento_equivalente_diferente_codigo");
    }

    [Theory]
    [InlineData(typeof(TipoDocumento), "Codigo", TamanhosMaximosDosDocumentos.CodigoDoTipo)]
    [InlineData(typeof(TipoDocumento), "Nome", TamanhosMaximosDosDocumentos.NomeDoTipo)]
    [InlineData(typeof(TipoDocumento), "Categoria", TamanhosMaximosDosDocumentos.CodigoDaCategoria)]
    [InlineData(typeof(CategoriaDocumento), "Codigo", TamanhosMaximosDosDocumentos.CodigoDaCategoria)]
    [InlineData(typeof(CondicaoAtendimentoEspecializado), "Nome", TamanhosMaximosDoAtendimento.NomeDaCondicao)]
    [InlineData(typeof(RecursoAcessibilidade), "Nome", TamanhosMaximosDoAtendimento.NomeDoRecurso)]
    [InlineData(typeof(TipoDeficiencia), "Nome", TamanhosMaximosDoAtendimento.NomeDoTipoDeDeficiencia)]
    public void Modelo_ColunasDosCadastros_UsamLimitesDeOrigem(Type entidade, string propriedade, int limite)
    {
        Modelo.Value.FindEntityType(entidade)!.FindProperty(propriedade)!.GetMaxLength().Should().Be(limite);
    }

    [Theory]
    [InlineData("peso", TamanhosMaximosDoPesoPorAreaDoEnem.DigitosDoPeso, TamanhosMaximosDoPesoPorAreaDoEnem.CasasDoPeso)]
    [InlineData("corte", TamanhosMaximosDoPesoPorAreaDoEnem.DigitosDoCorte, TamanhosMaximosDoPesoPorAreaDoEnem.CasasDoCorte)]
    public void AreaDoEnem_Colunas_UsamPrecisaoDoKernel(string coluna, int digitos, int casas)
    {
        StoreObjectIdentifier tabela = StoreObjectIdentifier.Table("areas_dos_pesos_do_enem", "configuracao");
        IProperty propriedade = Modelo.Value.GetEntityTypes().SelectMany(e => e.GetProperties())
            .Single(p => p.GetColumnName(tabela) == coluna);
        propriedade.GetPrecision().Should().Be(digitos);
        propriedade.GetScale().Should().Be(casas);
    }

    private static IModel Montar()
    {
        DbContextOptions<Contexto> options = new DbContextOptionsBuilder<Contexto>()
            .UseNpgsql("Host=localhost;Database=modelo;Username=x;Password=x").UseSnakeCaseNamingConvention().Options;
        using Contexto contexto = new(options);
        return contexto.GetService<IDesignTimeModel>().Model;
    }

    private sealed class Contexto(DbContextOptions<Contexto> options) : UniPlusDbContext(options)
    {
        protected override IReadOnlyList<IContribuicaoDoModulo> Contribuicoes { get; } = [new ConfiguracaoContribuicao()];
    }
}
