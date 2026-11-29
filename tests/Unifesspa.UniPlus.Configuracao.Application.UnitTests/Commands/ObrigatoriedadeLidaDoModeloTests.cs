namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura do indeferimento do documento e do grupo do modelo: o que o modelo não diz sobre ser obrigatório é
/// recusado, falso dito é aceito, e o grupo não declara nada sobre reenvio.
/// </summary>
public sealed class ObrigatoriedadeLidaDoModeloTests
{
    private const string Documento0 = "conjuntoDeDocumentos.documentosExigidos[0].indeferimento";
    private const string MensagemDoObrigatorio = "Informe se o documento é obrigatório.";

    private static ConteudoLido Ler(ConjuntoDeDocumentosDoModeloInput conjunto, out LeituraDoConteudo leitura)
    {
        leitura = new LeituraDoConteudo(new Dictionary<string, string>(StringComparer.Ordinal));
        return leitura.Ler(new ConteudoDoModeloInput(null, [], [], [], [], null, conjunto));
    }

    private static DocumentoExigidoDoModeloInput DocumentoCom(IndeferimentoDoDocumentoDoModeloInput? indeferimento) =>
        new("INSCRICAO", "RG", indeferimento!, null);

    private static IndeferimentoDoDocumentoDoModeloInput Indeferimento(bool? obrigatorio) => new(obrigatorio, "RETIRA_O_ACRESCIMO", []);

    private static IReadOnlyList<(string? Campo, string Codigo, string Mensagem)> RecusasDoDocumento(IndeferimentoDoDocumentoDoModeloInput? indeferimento)
    {
        Ler(ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(DocumentoCom(indeferimento)), out LeituraDoConteudo leitura);
        return [.. leitura.Recusas.Select(static e => (e.Field, e.Error.Code, e.Error.Message))];
    }

    [Fact(DisplayName = "O documento sem dizer se é obrigatório é recusado no campo obrigatorio do indeferimento")]
    public void Ler_DocumentoSemObrigatorio_Recusa() =>
        RecusasDoDocumento(Indeferimento(null)).Should().Equal(
            ($"{Documento0}.obrigatorio", ModeloFormularioErrorCodes.EntradaMalformada, MensagemDoObrigatorio));

    [Fact(DisplayName = "O documento sem o bloco de indeferimento é recusado só no campo obrigatorio")]
    public void Ler_DocumentoSemIndeferimento_RecusaSoAObrigatoriedade() =>
        RecusasDoDocumento(null).Should().Equal(
            ($"{Documento0}.obrigatorio", ModeloFormularioErrorCodes.EntradaMalformada, MensagemDoObrigatorio));

    [Fact(DisplayName = "O documento com falso dito na obrigatoriedade é lido sem recusa e guarda o valor")]
    public void Ler_DocumentoComFalsoDito_LeSemRecusa()
    {
        ConteudoLido lido = Ler(ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(DocumentoCom(Indeferimento(false))), out LeituraDoConteudo leitura);

        leitura.Recusas.Should().BeEmpty();
        IndeferimentoDoDocumentoDoModelo indeferimento = lido.ParaConteudo().Documentos.DocumentosExigidos.Single().Indeferimento;
        indeferimento.Obrigatorio.Should().BeFalse();
    }

    [Fact(DisplayName = "O grupo com documentos e indeferimento só com a consequência é lido sem recusa")]
    public void Ler_GrupoComIndeferimento_LeSemRecusa()
    {
        GrupoDeDocumentosDoModeloInput grupo = new(1, new IndeferimentoDoGrupoDeDocumentosDoModeloInput("RETIRA_O_ACRESCIMO", []), [DocumentoCom(Indeferimento(true))]);

        ConteudoLido lido = Ler(ConjuntoDeDocumentosDoModeloBuilder.Vazio().ComGrupos(grupo).Construir(), out LeituraDoConteudo leitura);

        leitura.Recusas.Should().BeEmpty();
        lido.ParaConteudo().Documentos.GruposDeDocumentos.Single().Indeferimento!.ConsequenciaDoDescumprimento.Should().Be("RETIRA_O_ACRESCIMO");
    }

    [Fact(DisplayName = "O grupo sem bloco de indeferimento continua sem recusa")]
    public void Ler_GrupoSemIndeferimento_LeSemRecusa()
    {
        DocumentoExigidoDoModeloInput documento = DocumentoCom(Indeferimento(true));

        Ler(ConjuntoDeDocumentosDoModeloBuilder.Vazio().ComGrupos(ConjuntoDeDocumentosDoModeloBuilder.Grupo(1, documento)).Construir(), out LeituraDoConteudo leitura);

        leitura.Recusas.Should().BeEmpty();
    }
}
