namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosColisoesComRecusasTests
{
    [Fact]
    public async Task Handle_CodigoEnviadoColideComCalculoEOcorrenciaRecusada_ApontaColisaoUmaVez()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("COR_RACA",
            [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0)
            .ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id),
            new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item, item with { Ordem = 1 }]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[1].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens", ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado),
            (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_CitacoesAoRepetidoEIndependenteComOcorrenciaRecusada_OmiteSomenteRepetido()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput recusado = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0)
            .ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        DadoColetadoInput aceito = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 1)
            .ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        DadoColetadoInput citacao = ItemComCitacoes();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id),
            new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
                [recusado, aceito, aceito with { Ordem = 2 }, citacao]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[3].regras.exibicao[0][1].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }
    private static DadoColetadoInput ItemComCitacoes() => EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 3)
        .ComRotulo("Renda").ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "PRETA"),
            Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59")]]).Construir();
}
