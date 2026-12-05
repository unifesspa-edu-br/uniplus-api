namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Xunit;

/// <summary>
/// O documento recebido traz um item de um formulário, e o congelamento acrescenta outros dois antes dele: o caminho do item que veio do
/// documento volta à posição dele no documento, e o do item acrescentado aponta a lista, sem lançar.
/// </summary>
public sealed class ParteAcrescentadaNaOrigemTests
{
    private const string Itens = "formularios[0].itens";

    private static OrigemNoDocumento DocumentoComUmItemEDoisAcrescentadosAntes() =>
        OrigemNoDocumento.DasPartes(
            new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal)
            {
                [Itens] = [OrigemNoDocumento.SemOrigem, OrigemNoDocumento.SemOrigem, 0],
            },
            new Dictionary<object, int>());

    [Fact(DisplayName = "O item que veio do documento volta à posição dele no documento")]
    public void Converter_ItemDoDocumento_DevolveAPosicaoNoDocumento() =>
        PonteiroNoDocumento.Converter("formularios[0].itens[2].dadoCodigo", DocumentoComUmItemEDoisAcrescentadosAntes())
            .Should().Be("/formularios/0/itens/0/codigoDoDado");

    [Theory(DisplayName = "O item que o congelamento acrescentou aponta a lista de itens do formulário")]
    [InlineData("formularios[0].itens[0].dadoCodigo")]
    [InlineData("formularios[0].itens[1].rotulo")]
    [InlineData("formularios[0].itens[1]")]
    public void Converter_ItemAcrescentado_ApontaALista(string campo) =>
        PonteiroNoDocumento.Converter(campo, DocumentoComUmItemEDoisAcrescentadosAntes()).Should().Be("/formularios/0/itens");

    [Fact(DisplayName = "A posição que a lista da origem não tem continua sendo defeito de quem a emitiu")]
    public void PosicaoDeOrigem_ForaDaLista_Lanca()
    {
        OrigemNoDocumento origem = DocumentoComUmItemEDoisAcrescentadosAntes();

        Action acao = () => origem.PosicaoDeOrigem(Itens, 3);

        acao.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "A parte sem origem só vem depois das que o documento trouxe, na ordem da configuração")]
    public void NaOrdemDeOrigem_ParteSemOrigem_VemDepois() =>
        DocumentoComUmItemEDoisAcrescentadosAntes().NaOrdemDeOrigem(Itens, 3).Should().Equal(2, 0, 1);

    [Fact(DisplayName = "Só a posição sem origem na lista conhecida é dada como ausente do documento")]
    public void TemPosicaoDeOrigem_SoNegaAParteSemOrigem()
    {
        OrigemNoDocumento origem = DocumentoComUmItemEDoisAcrescentadosAntes();

        origem.TemPosicaoDeOrigem(Itens, 2).Should().BeTrue();
        origem.TemPosicaoDeOrigem(Itens, 0).Should().BeFalse();
        origem.TemPosicaoDeOrigem("formularios[0].paginas", 0).Should().BeTrue("a origem não guarda essa lista");
    }
}
