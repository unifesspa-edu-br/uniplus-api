namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed partial class GruposEInscricaoNaColetaDeDadosTests
{
    [Fact(DisplayName = "Operador incompatível na regra do item aponta o campo")]
    public async Task Handle_ItemCitaDadoComOperadorInvalido_IdentificaCampo()
    {
        Result resultado = await DefinirNaHabilitacaoAsync(
            ProcessoEmRascunho(),
            [
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "MAIOR_IGUAL", "DE_18_A_59")]]).Construir(),
        ]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("itens[0].regras.exibicao[0][0].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio),
            ("itens[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoNaoConhecido"));
    }


    [Fact(DisplayName = "Operador incompatível na regra do grupo aponta o campo")]
    public async Task Handle_GrupoCitaDadoComOperadorInvalido_IdentificaCampo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        GrupoColetadoInput grupo = ComExibicao(Composicao(), [[Condicao("FAIXA_DE_RENDA", "MAIOR_IGUAL", "MENOR_DE_18")]]);

        Result resultado = await HandleAsync(mocks, ComGrupo(processo, grupo));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("grupos[0].regras.exibicao[0][0].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio),
            ("grupos[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoNaoConhecido"));
    }


    [Fact]
    public async Task Handle_ItemCitaFaixaDeRendaNaoConhecida_RecusaPeloGrafo()
    {
        Result resultado = await DefinirNaHabilitacaoAsync(ProcessoEmRascunho(),
            [EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59")]]).Construir()]);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(Unifesspa.UniPlus.Regras.Formularios.GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public async Task Handle_GrupoCitaFaixaDeRendaNaoConhecida_RecusaPeloGrafo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        GrupoColetadoInput grupo = ComExibicao(Composicao(), [[Condicao("FAIXA_DE_RENDA", "IGUAL", "MENOR_DE_18")]]);
        Result resultado = await HandleAsync(mocks, ComGrupo(processo, grupo));
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(Unifesspa.UniPlus.Regras.Formularios.GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }
}
