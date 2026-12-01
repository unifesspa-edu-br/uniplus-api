namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>
/// O formulário da exigência de documento e o preenchimento do aceite no modelo.
/// </summary>
public sealed class ExigenciaEAceiteDoFormularioNoModeloTests
{
    private const int TamanhoMaximoDoCodigoDoFormulario = 60;

    [Fact(DisplayName = "A exigência de documento guarda o código do formulário, obrigatório e de até 60 caracteres")]
    public void Exigencia_CodigoDoFormulario_EObrigatorioEDeAte60Caracteres()
    {
        IProperty propriedade = ModeloDaSelecao.Propriedade(typeof(DocumentoExigido), nameof(DocumentoExigido.FormularioCodigo));

        propriedade.IsNullable.Should().BeFalse();
        propriedade.GetMaxLength().Should().Be(TamanhoMaximoDoCodigoDoFormulario);
    }

    [Fact(DisplayName = "A exigência de documento cita o formulário só pelo código, sem chave estrangeira nem índice próprio")]
    public void Exigencia_Formulario_SemChaveEstrangeiraNemIndice()
    {
        IEntityType exigencia = ModeloDaSelecao.Entidade(typeof(DocumentoExigido));

        exigencia.GetForeignKeys().Should().NotContain(static f => f.PrincipalEntityType.ClrType == typeof(FormularioProcesso));
        exigencia.GetIndexes().Should().NotContain(static i => i.Properties.Any(static p => p.Name == nameof(DocumentoExigido.FormularioCodigo)));
    }

    [Fact(DisplayName = "A exigência de documento só admite o código do formulário na forma do código")]
    public void Exigencia_CodigoDoFormulario_TemRestricaoDeFormato() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(DocumentoExigido), "ck_documentos_exigidos_formulario_codigo_formato")
            .Should().StartWith("formulario_codigo ~ '");

    [Fact(DisplayName = "A coluna do formulário da exigência de documento tem comentário")]
    public void Exigencia_ColunaDoFormulario_TemComentario() =>
        ModeloDaSelecao.Propriedade(typeof(DocumentoExigido), nameof(DocumentoExigido.FormularioCodigo))
            .GetComment().Should().NotBeNullOrWhiteSpace();

    [Fact]
    public void Aceite_PreenchimentoEOrdem_TemIndiceUnico()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("aceites_da_inscricao", "ux_aceites_da_inscricao_ordem");
        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("preenchimento_id", "ordem");
    }

    [Fact]
    public void Aceite_FormularioCodigo_NaoTemColunaNemRestricao()
    {
        ModeloDaSelecao.Colunas("aceites_da_inscricao").Should().NotContain(c => c.Nome == "formulario_codigo");
        ModeloDaSelecao.Entidade(typeof(AceiteDaInscricaoRecord)).GetCheckConstraints()
            .Should().NotContain(c => c.Name == "ck_aceites_da_inscricao_formulario_codigo_formato");
    }

    [Fact]
    public void Aceite_Preenchimento_TemChaveObrigatoriaSemCascata()
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(typeof(AceiteDaInscricaoRecord));
        IProperty propriedade = entidade.FindProperty(nameof(AceiteDaInscricaoRecord.PreenchimentoId))!;
        propriedade.IsNullable.Should().BeFalse();
        propriedade.GetComment().Should().NotBeNullOrWhiteSpace();
        entidade.GetForeignKeys().Should().Contain(f => f.GetConstraintName() == "fk_aceites_da_inscricao_preenchimentos_do_formulario" && f.DeleteBehavior == DeleteBehavior.NoAction);
    }
}
