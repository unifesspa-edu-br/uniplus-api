namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class PosicoesDaColetaMescladaTests
{
    [Fact]
    public async Task Handle_InscricaoComBasicosAcrescentados_ApontaCitacaoNoItemEnviado()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        Result resultado = await DefinirNaInscricaoAsync(NovosMocks(processo, processo.Id), processo,
        [
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA")
                .NaSecao(FormularioDeTeste.Secao).ExibidoQuando([[Condicao("OPCAO_LISTA_ESPERA", "IGUAL", "MEDICINA")]]).Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("OPCAO_LISTA_ESPERA", 1).ComRotulo("Opção").DoTipo("ESCOLHA_UNICA")
                .ComObrigatoriedade("NUNCA").NaSecao(FormularioDeTeste.Secao).Construir(),
        ]);

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[0].regras.exibicao[0][0].dado"));
    }
    [Fact]
    public async Task Handle_MesmoParComPrimeiroRecusado_ApontaCitacaoDoSegundo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await DefinirNaHabilitacaoAsync(processo,
        [
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA")
                .ExibidoQuando([[Condicao("BAIXA_RENDA", "IGUAL", true)]]).Construir(),
            EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Baixa renda").Construir(),
        ]);

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "itens[0].apresentacao.tipoDeCampo"),
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.DadoDuplicado, null),
            (GrafoFormularioErrorCodes.CitaDadoPosterior, "itens[1].regras.exibicao[0][0].dado"));
    }
}
