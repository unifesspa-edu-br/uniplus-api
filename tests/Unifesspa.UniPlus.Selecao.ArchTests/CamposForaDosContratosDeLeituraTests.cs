namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Members.PropertyMembers;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Type = System.Type;

/// <summary>
/// O que o contrato de leitura não pode carregar: endereço de armazenamento, atributo documental do ato (que é de
/// Publicações) e a ordem interna de registro, que só serve para desempatar.
/// </summary>
public sealed class CamposForaDosContratosDeLeituraTests
{
    private const string OrdemDeRegistro = "OrdemDeRegistro";

    private static readonly string[] AtributosDocumentaisDoAto = ["Natureza", "TipoAtoCodigo", "DataDoAto", "Numero", "Assinante", "Orgao", "Serie"];

    private const string EnderecoDeArmazenamento = "(?i)(ObjectKey|Url)";

    private static PropertyMembersShouldConjunction SemNomeCasando(Type tipo, string expressao) =>
        PropertyMembers().That().AreDeclaredIn(tipo).Should().NotHaveNameMatching(expressao);

    private static string Exatamente(IEnumerable<string> nomes) => "^(" + string.Join('|', nomes) + ")$";

    private static void Reprova(IArchRule regra)
    {
        Action verificar = () => regra.Check(ArquiteturaDaSelecao.Produto);

        verificar.Should().Throw<FailedArchRuleException>();
    }

    [Fact(DisplayName = "O contrato do documento não tem onde carregar chave de objeto nem URL de armazenamento")]
    public void DocumentoDoEdital_NaoExpoeEnderecoDeArmazenamento() =>
        SemNomeCasando(typeof(DocumentoAPublicarDto), EnderecoDeArmazenamento).Check(ArquiteturaDaSelecao.Produto);

    [Fact(DisplayName = "O contrato do snapshot vigente não republica atributo documental do ato, que pertence a Publicações")]
    public void SnapshotVigente_NaoCarregaAtributoDocumental() =>
        SemNomeCasando(typeof(SnapshotVigenteDto), Exatamente(AtributosDocumentaisDoAto)).Check(ArquiteturaDaSelecao.Produto);

    [Theory(DisplayName = "A ordem de registro não sai no contrato")]
    [InlineData(typeof(AtoDoProcessoDto))]
    [InlineData(typeof(LoteDeNotasDoEnemDto))]
    public void OrdemDeRegistro_ForaDoContrato(Type contrato) =>
        SemNomeCasando(contrato, Exatamente([OrdemDeRegistro])).Check(ArquiteturaDaSelecao.Produto);

    [Fact(DisplayName = "Controle: a regra de endereço de armazenamento reprova a entidade do documento, que guarda a chave do objeto")]
    public void Controle_RegraReprovaEntidadeComChaveDeObjeto() =>
        Reprova(SemNomeCasando(typeof(DocumentoAPublicar), EnderecoDeArmazenamento));

    [Fact(DisplayName = "Controle: a regra de atributo documental reprova a entidade do ato, que os guarda")]
    public void Controle_RegraReprovaEntidadeComAtributoDocumental() =>
        Reprova(SemNomeCasando(typeof(AtoDoProcesso), Exatamente(AtributosDocumentaisDoAto)));

    [Fact(DisplayName = "Controle: a regra da ordem de registro reprova a entidade do ato, que a guarda")]
    public void Controle_RegraReprovaEntidadeComOrdemDeRegistro() =>
        Reprova(SemNomeCasando(typeof(AtoDoProcesso), Exatamente([OrdemDeRegistro])));
}
