namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que a apresentação devolve nas regras volta aceito, sem transformação do cliente, pelo pedido de avaliação:
/// as regras do portável têm o código como texto, a forma que o pedido lê.
/// </summary>
public sealed class RegrasDoPortavelIdaEVoltaTests
{
    private static readonly JsonSerializerOptions Fio = new(JsonSerializerDefaults.Web);

    private static DefinicaoFormulario DefinicaoComUmaRestricaoDeCadaTipo()
    {
        PredicadoDnf anterior = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("ANTERIOR", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        RestricaoValor[] restricoes =
        [
            RestricoesDeValor.Faixa(1m, 9m).Value!,
            RestricoesDeValor.Tamanho(1, 9).Value!,
            RestricoesDeValor.Opcoes([(anterior, ["B", "A"])]).Value!,
            RestricoesDeValor.DasRespostas(["ANTERIOR"]).Value!,
            RestricoesDeValor.DaUf(["NATURALIDADE_UF"]).Value!,
            RestricoesDeValor.FaixaDeData(RestricoesDeValor.Limite("ENVIO", null, -18, 0).Value!, null).Value!,
        ];
        DefinicaoItem item = new("CAMPO", anterior, Obrigatoriedade.Quando(anterior), restricoes, new Impedimento(anterior, "Não pode se inscrever."));

        return new DefinicaoFormulario([new DefinicaoPagina("DADOS", null, [item], [])], [], [], []);
    }

    [Fact(DisplayName = "As regras do portável saem com o código do tipo de cada restrição como texto")]
    public void De_RestricoesDoItem_LevamOCodigoDoTipoComoTexto()
    {
        FormularioPortavel portavel = FormularioPortavel.De(DefinicaoComUmaRestricaoDeCadaTipo());

        portavel.Paginas!.Single().Itens.Single().Regras.Restricoes!.Select(static r => r.Tipo).Should().Equal(
            "FAIXA_NUMERICA", "TAMANHO_TEXTO", "OPCOES_PERMITIDAS", "OPCOES_DAS_RESPOSTAS", "MUNICIPIOS_DA_UF", "FAIXA_DE_DATA");
    }

    [Fact(DisplayName = "As regras que a apresentação devolve voltam aceitas pelo pedido de avaliação e dão a mesma definição")]
    public void ParaDefinicao_PortavelLidoDoFio_VoltaAceitoEIgualAoOriginal()
    {
        DefinicaoFormulario original = DefinicaoComUmaRestricaoDeCadaTipo();
        string fio = JsonSerializer.Serialize(FormularioPortavel.De(original), Fio);

        FormularioPortavel recebido = JsonSerializer.Deserialize<FormularioPortavel>(fio, Fio)!;
        Result<DefinicaoFormulario> volta = recebido.ParaDefinicao();

        volta.IsSuccess.Should().BeTrue(volta.Error?.Message);
        JsonSerializer.Serialize(FormularioPortavel.De(volta.Value!), Fio).Should().Be(fio);
    }
}
