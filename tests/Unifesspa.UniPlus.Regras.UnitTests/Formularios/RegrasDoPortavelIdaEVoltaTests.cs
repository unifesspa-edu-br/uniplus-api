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

        portavel.Paginas!.Single().Itens!.Single().Regras!.Restricoes!.Select(static r => r.Tipo).Should().Equal(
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

    private static DefinicaoFormulario DefinicaoComGrupoTermoEDerivacao()
    {
        PredicadoDnf anterior = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("ANTERIOR", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoItem subitem = new("NOME", null, Obrigatoriedade.Sempre, [], null);
        DefinicaoGrupo grupo = new("FAMILIA", anterior, Obrigatoriedade.Quando(anterior), 0, 3, [subitem], false);
        DefinicaoTermo termo = new("TERMO", anterior, Obrigatoriedade.Quando(anterior));
        DerivacaoDoDado derivacao = DerivacaoDoDado.CriarBooleana("DERIVADO", [RegraDerivacao.CriarBooleana(anterior)], ["ANTERIOR"]).Value!;

        return new DefinicaoFormulario([new DefinicaoPagina("DADOS", anterior, [], [grupo])], [termo], [derivacao], []);
    }

    [Fact(DisplayName = "O portável sai e entra só com código nos campos de tipo, obrigatoriedade e exibição")]
    public void De_PortavelCompleto_NaoTemObjetoComCodigoERotulo()
    {
        JsonElement[] fios =
        [
            JsonSerializer.SerializeToElement(FormularioPortavel.De(DefinicaoComUmaRestricaoDeCadaTipo()), Fio),
            JsonSerializer.SerializeToElement(FormularioPortavel.De(DefinicaoComGrupoTermoEDerivacao()), Fio),
        ];

        fios.Should().AllSatisfy(static fio => TemObjetoComCodigoERotulo(fio).Should().BeFalse());
    }

    [Fact(DisplayName = "O portável com grupo, termo e derivação exportado, importado e lido de novo dá o mesmo conteúdo")]
    public void ParaDefinicao_PortavelComGrupoTermoEDerivacao_VoltaIgualAoOriginal()
    {
        string fio = JsonSerializer.Serialize(FormularioPortavel.De(DefinicaoComGrupoTermoEDerivacao()), Fio);

        Result<DefinicaoFormulario> volta = JsonSerializer.Deserialize<FormularioPortavel>(fio, Fio)!.ParaDefinicao();

        volta.IsSuccess.Should().BeTrue(volta.Error?.Message);
        JsonSerializer.Serialize(FormularioPortavel.De(volta.Value!), Fio).Should().Be(fio);
    }

    private static bool TemObjetoComCodigoERotulo(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Object => elemento.EnumerateObject().Any(static p => p.Name == "codigo")
            && elemento.EnumerateObject().Any(static p => p.Name == "rotulo")
            || elemento.EnumerateObject().Any(static p => TemObjetoComCodigoERotulo(p.Value)),
        JsonValueKind.Array => elemento.EnumerateArray().Any(TemObjetoComCodigoERotulo),
        _ => false,
    };
}
