namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CitacoesDeDerivacoesComCodigoRepetidoTests
{
    [Fact]
    public void DefinirDadosColetados_DerivacaoDependeDeCodigoRepetido_OmiteSomenteSuaCitacao()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar().Processo;
        processo.DefinirRegrasDerivacao([Derivacao("DERIVADO", "A"), Derivacao("INDEPENDENTE", "AUSENTE")]).IsSuccess.Should().BeTrue();
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("A", 0), Item("A", 1), Item("C", 2, "DERIVADO"), Item("D", 3, "INDEPENDENTE")], CasosDeCitacaoDosFormularios.Catalogo());
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[2].regras.exibicao[0][0].dado"),
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "itens[3].regras.exibicao[0][0].dado"));
    }

    private static ConfiguracaoDerivacaoDado Derivacao(string codigo, string dependencia) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [RegraDerivacaoConfigurada.Criar(0, "SIM",
            [CondicaoRegraDerivacao.Criar(0, dependencia, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;

    private static DadoColetado Item(string codigo, int ordem, string? citado = null)
    {
        DadoColetadoDeTeste item = DadoColetadoDeTeste.Coletando(codigo, ordem);
        return citado is null ? item.Construir() : item.ExibidoQuando(ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
    }
}
