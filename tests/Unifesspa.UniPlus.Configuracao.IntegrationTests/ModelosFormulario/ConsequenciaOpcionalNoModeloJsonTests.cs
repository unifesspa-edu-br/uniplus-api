namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;

public sealed class ConsequenciaOpcionalNoModeloJsonTests
{
    [Fact(DisplayName = "O documento e o grupo sem consequência voltam sem consequência, e o grupo sem nada declarado volta sem indeferimento")]
    public void Serializar_SemConsequencia_VoltaSemConsequencia()
    {
        DocumentoExigidoDoModelo documento = new("INSCRICAO", "RG", null,
            new IndeferimentoDoDocumentoDoModelo(true, null, []), RequisitosDoDocumentoDoModelo.AindaNaoEscolhidos);
        GrupoDeDocumentosDoModelo grupo = new(1, new IndeferimentoDoGrupoDeDocumentosDoModelo(null, []), [documento]);
        ConteudoDoModelo original = new(null, [], [], [], [], [], new([documento], [grupo]));
        ConteudoDoModelo lido = ConteudoDoModeloJson.Desserializar(ConteudoDoModeloJson.Serializar(original));
        lido.Documentos.DocumentosExigidos.Single().Indeferimento.ConsequenciaDoDescumprimento.Should().BeNull();
        lido.Documentos.GruposDeDocumentos.Single().Indeferimento.Should().BeNull();
    }
}
