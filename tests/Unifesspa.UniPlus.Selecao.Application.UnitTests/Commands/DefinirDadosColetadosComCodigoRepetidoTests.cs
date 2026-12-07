namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosComCodigoRepetidoTests
{
    [Fact]
    public async Task Handle_PreenchimentoRecusadoERepeticao_AcumulaCitacaoIndependente()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput invalido = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        DadoColetadoInput repetido = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Renda").Construir();
        DadoColetadoInput citacao = EntradaDoDadoColetadoDeTeste.Coletando("DATA_NASCIMENTO", 3).ComRotulo("Data").DoTipo("DATA")
            .ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59")]]).Construir();
        DefinirDadosColetadosCommand comando = new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
            [invalido, repetido, repetido with { Ordem = 2 }, citacao]);
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), comando);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[3].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
        processo.DadosColetados.Should().BeEmpty();
    }
}
