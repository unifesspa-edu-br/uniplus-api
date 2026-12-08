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
    [Fact]
    public async Task Handle_UmaOcorrenciaRecusada_ApontaRepeticao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        DadoColetadoInput aceito = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 1).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item, aceito]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_TodasOcorrenciasRecusadas_ApontaRepeticaoUmaVez()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item, item with { Ordem = 1 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[1].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }
    [Fact]
    public async Task Handle_RepeticaoEntreAceitos_ApontaUmaVez()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item, item with { Ordem = 1 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoRepetido_NaoRepeteTextoLivre()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("texto livre", 0).ComRotulo("Campo").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item, item with { Ordem = 1 }]));
        resultado.Errors.Should().NotContain(static e => e.Error.Code == GrafoFormularioErrorCodes.DadoDuplicado);
        resultado.Errors.Should().NotContain(static e => e.Error.Message.Contains("texto livre", StringComparison.Ordinal));
    }
    [Fact]
    public async Task Handle_ItensAusentesEGruposRepetidos_ApontaCodigos()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = Composicao();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id),
            new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), null, [grupo, grupo with { Ordem = 2 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens", CodigosDeValidacao.Obrigatorio), (null, GrafoFormularioErrorCodes.DadoDuplicado),
            (null, GrafoFormularioErrorCodes.DadoDuplicado), (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_DoisCodigosRepetidosRecusados_ApontaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput primeiro = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        DadoColetadoInput segundo = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Renda").DoTipo("INVALIDO").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
            [primeiro, segundo, primeiro with { Ordem = 2 }, segundo with { Ordem = 3 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[1].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[2].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[3].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            (null, GrafoFormularioErrorCodes.DadoDuplicado), (null, GrafoFormularioErrorCodes.DadoDuplicado));
        resultado.Errors[^2].Origem.Should().Be("COR_RACA");
        resultado.Errors[^1].Origem.Should().Be("BAIXA_RENDA");
    }
    [Fact]
    public async Task Handle_DadoDesconhecidoRepetido_ApontaRecusasDoCatalogoERepeticao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("DADO_INEXISTENTE", 0).ComRotulo("Dado").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
            [item, item with { Ordem = 1 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido),
            ("itens[1].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido), (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_GrupoGravadoOmitidoEItemRecusadoComMesmoCodigo_ApontaRepeticao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        (await HandleAsync(NovosMocks(processo, processo.Id), ComGrupo(processo, Composicao()))).IsSuccess.Should().BeTrue();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COMPOSICAO_FAMILIAR").ComRotulo("Campo").DoTipo("INVALIDO").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [item]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido), (null, GrafoFormularioErrorCodes.DadoDuplicado),
            (null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }
    [Fact]
    public async Task Handle_CodigosNulos_NaoApontaRepeticao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").Construir() with { DadoCodigo = null! };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(),
            [item, item with { Ordem = 1 }]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoCodigoObrigatorio),
            ("itens[1].dadoCodigo", ItemFormularioErrorCodes.DadoCodigoObrigatorio));
    }
    [Fact]
    public async Task Handle_OrdensAusentesDeCodigosDistintos_NaoApontaOrdemRepetida()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput primeiro = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Cor").Construir() with { Ordem = null };
        DadoColetadoInput segundo = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Renda").Construir() with { Ordem = null };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), [primeiro, segundo]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].ordem", CodigosDeValidacao.Obrigatorio), ("itens[1].ordem", CodigosDeValidacao.Obrigatorio),
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio));
    }
}
