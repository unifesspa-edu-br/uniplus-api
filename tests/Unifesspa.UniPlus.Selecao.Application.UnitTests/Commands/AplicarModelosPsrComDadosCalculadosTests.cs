namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicarModelosPsrComDadosCalculadosTests
{
    [Theory]
    [InlineData("PSR_INSCRICAO_SEM_PROVA")]
    [InlineData("PSR_INSCRICAO_COM_PROVA")]
    public async Task Aplicar_RegrasDeReservaDosModelosPsr_Aceita(string codigo)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, Itens()) with { Codigo = codigo };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(e => $"{e.Field}: {e.Error.Code} {e.Error.Message}")));
        resultado.Value!.DerivacoesMantidas.Should().Contain("OPTOU_PELAS_COTAS_DA_LEI");
        resultado.Value.DerivacoesCopiadas.Should().Contain("EGRESSO_ESCOLA_PUBLICA");
    }

    private static CenarioDaAplicacaoDoModeloDeFormulario Cenario()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Ofertada("LI_EP", NaturezaLegalModalidade.CotaReservada, Quando(OpcaoPelasCotasDaLei.Dado, true)));
        foreach (string codigo in new[] { "INDIGENA", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA" })
            cenario.Catalogo.Add(Declarado(codigo));
        int indice = cenario.Catalogo.FindIndex(d => d.Codigo == "BAIXA_RENDA");
        cenario.Catalogo[indice] = cenario.Catalogo[indice] with { Ativo = true };
        int cor = cenario.Catalogo.FindIndex(d => d.Codigo == "COR_RACA");
        cenario.Catalogo[cor] = cenario.Catalogo[cor] with
        {
            ValoresDominio = ["PRETA", "PARDA", "INDIGENA"],
            ValoresDominioDeclarados = [new("PRETA", "Preta", 0, true), new("PARDA", "Parda", 1, true), new("INDIGENA", "Indígena", 2, true)]
        };
        return cenario;
    }

    private static IReadOnlyList<DadoColetadoInput> Itens() =>
    [
        Item("CERTIFICADO", 0),
        ItemQueCita(Item("CONCORRER_EP", 1), "EGRESSO_ESCOLA_PUBLICA", "IGUAL", true),
        ComExibicao("INDIGENA", 2, [Cotas(), Condicao("COR_RACA", "IGUAL", "INDIGENA")]),
        ComExibicao("QUILOMBOLA", 3, [Cotas(), Condicao("COR_RACA", "DIFERENTE", "INDIGENA")]),
        ComExibicao("CONCORRER_PPI", 4, [Cotas(), Condicao("COR_RACA", "ALGUM_DE", new[] { "PRETA", "PARDA" })],
            [Cotas(), Condicao("COR_RACA", "IGUAL", "INDIGENA"), Condicao("INDIGENA", "IGUAL", true)]),
        ComExibicao("CONCORRER_Q", 5, [Cotas(), Condicao("QUILOMBOLA", "IGUAL", true)]),
        ComExibicao("BAIXA_RENDA", 6, [Cotas()]),
        ComExibicao("CONCORRER_RENDA", 7, [Cotas(), Condicao("BAIXA_RENDA", "IGUAL", true)]),
    ];

    private static DadoColetadoInput ComExibicao(string codigo, int ordem, params CondicaoPrecondicaoInput[][] grupos)
    {
        DadoColetadoInput item = Item(codigo, ordem);
        return item with { Regras = item.Regras! with { Exibicao = grupos } };
    }

    private static CondicaoPrecondicaoInput Cotas() => Condicao("OPTOU_PELAS_COTAS_DA_LEI", "IGUAL", true);

    private static CondicaoPrecondicaoInput Condicao(string dado, string operador, object valor) =>
        new(dado, operador, JsonSerializer.SerializeToElement(valor));
}
