namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// As listas da coleta ficam na ordem canônica da configuração, e não na ordem em que vieram no documento: os formulários pelo código,
/// e os itens de cada formulário pela ordem declarada. A posição que a recusa aponta é a de origem do item na posição canônica dele.
/// </summary>
public sealed class ListasDaColetaNaOrdemCanonicaTests
{
    private const string Zeta = "ZETA";
    private const string Alfa = "ALFA";

    [Fact(DisplayName = "O formulário de código posterior enviado antes do anterior ocupa a segunda posição canônica e conserva a posição enviada")]
    public void Formularios_ComCodigoPosteriorEnviadoAntes_SeguemOCodigo()
    {
        ColetaLida lida = Ler(DoFormulario(0, Zeta), DoFormulario(1, Alfa));

        lida.Origem.PosicaoDeOrigem("formularios", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios", 1).Should().Be(0);
    }

    [Fact(DisplayName = "Os itens do formulário de código anterior ficam na lista da posição canônica zero, ainda que ele venha em segundo no documento")]
    public void ItensDoFormulario_SeNomeiamPelaPosicaoCanonicaDele()
    {
        ColetaLida lida = Ler(
            DoFormulario(0, Zeta).ComItens(Item(0, Renda, 1)),
            DoFormulario(1, Alfa).ComItens(Item(0, Escolaridade, 1), Item(1, BaixaRenda, 2)));

        lida.Origem.PosicaoDeOrigem("formularios[0].itens", 1).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[1].itens", 0).Should().Be(0);
    }

    [Fact(DisplayName = "Os itens enviados fora da ordem declarada ocupam a posição canônica da ordem e conservam a posição enviada")]
    public void Itens_EnviadosForaDaOrdemDeclarada_SeguemAOrdem()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, Renda, 2), Item(1, Escolaridade, 1)));

        lida.Origem.PosicaoDeOrigem("formularios[0].itens", 0).Should().Be(1);
        lida.Origem.PosicaoDeOrigem("formularios[0].itens", 1).Should().Be(0);
    }
}
