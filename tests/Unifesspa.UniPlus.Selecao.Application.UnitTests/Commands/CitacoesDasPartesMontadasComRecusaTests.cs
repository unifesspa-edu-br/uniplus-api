namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class CitacoesDasPartesMontadasComRecusaTests
{
    [Fact]
    public async Task Handle_RestricaoComDadoForaDoCatalogo_DevolveUmaRecusa()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor")
            .DoTipo("ESCOLHA_UNICA").ComRestricoes(new RestricaoValorInput("OPCOES_DAS_RESPOSTAS", Dados: ["AUSENTE"]))
            .Construir();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, [item]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("itens[0].regras.restricoes[0].dados", "ItemFormulario.DadoDesconhecido"));
    }

    [Fact]
    public async Task Handle_CampoRepetidoComPrimeiroRecusado_ApontaSegundaOcorrencia()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO_FAMILIAR", 1)
            .NaSecao(Composicao().PaginaCodigo).ComRotulo("Composição familiar").ComOcorrencias(0, 10)
            .ComCampos(EntradaDoDadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 1).DoTipo("INVALIDO").Construir(),
                EntradaDoDadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 1).ComRotulo("Menor")
                    .ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59")]]).Construir()).Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComGrupo(processo, grupo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].subitens[0].apresentacao.tipoDeCampo", "ItemFormulario.TipoDeCampoInvalido"),
            (null, "GrafoFormulario.OrdemDuplicada"),
            (null, "GrafoFormulario.DadoDuplicado"),
            ("grupos[0].subitens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_ItemComRegraRecusadaECitacaoPosterior_DevolveAmbasNaPosicaoEnviada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput posterior = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 2).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Renda")
            .ExibidoQuando([[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]]).Construir();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, [posterior, item]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[1].regras.exibicao[0][0].operador", "PredicadoDnf.OperadorIncompativelComDominio"),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_GrupoComCampoRecusadoEOutroCitandoDadoAusente_DevolveAmbas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO_FAMILIAR", 1)
            .NaSecao(Composicao().PaginaCodigo).ComRotulo("Composição familiar").ComOcorrencias(0, 10)
            .ComCampos(EntradaDoDadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA").DoTipo("INVALIDO").Construir(),
                EntradaDoDadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA", 1).ComRotulo("Menor")
                    .ExibidoQuando([[Condicao("FAIXA_DE_RENDA", "IGUAL", "DE_18_A_59"),
                        Condicao("PARENTESCO_MEMBRO_FAMILIA", "IGUAL", "FILHO")]]).Construir()).Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), ComGrupo(processo, grupo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].subitens[0].apresentacao.tipoDeCampo", "ItemFormulario.TipoDeCampoInvalido"),
            ("grupos[0].subitens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_CitacaoAoItemMontadoComRecusa_NaoCriaRecusaDeDadoDesconhecido()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput recusado = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda")
            .ExibidoQuando([[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]]).Construir();
        DadoColetadoInput citante = EntradaDoDadoColetadoDeTeste.Coletando("NOME_SOCIAL", 1).ComRotulo("Nome").DoTipo("TEXTO")
            .ExibidoQuando([[Condicao("BAIXA_RENDA", "IGUAL", true)]]).Construir();
        DadoColetadoInput posterior = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 2).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, [citante, posterior, recusado]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[2].regras.exibicao[0][0].operador", "PredicadoDnf.OperadorIncompativelComDominio"),
            ("itens[2].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
        processo.DadosColetados.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ItemRecusadoCitaCalculadoDoSistemaComOrigemPosterior_DevolveAmbas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda")
            .ComObrigatoriedade("QUANDO", [[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]])
            .ExibidoQuando([[Condicao("FAIXA_ETARIA", "IGUAL", 18)]]).Construir();
        DadoColetadoInput nascimento = EntradaDoDadoColetadoDeTeste.Coletando("DATA_NASCIMENTO", 2).ComRotulo("Nascimento").DoTipo("DATA").Construir();
        DadoColetadoInput cor = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 1).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, [nascimento, item, cor]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[1].regras.obrigatoriedade.predicado[0][0].operador", "PredicadoDnf.OperadorIncompativelComDominio"),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior),
            ("itens[1].regras.obrigatoriedade.predicado[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Aplicar_ItemRecusadoCitaDadoDerivadoDeInformadoPosterior_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("CERTIFICADO", 0).NaSecao("DADOS")
            .ComObrigatoriedade("QUANDO", [[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]])
            .ExibidoQuando([[Condicao("FLAG", "IGUAL", true)]]).Construir();
        ModeloFormularioView modelo = CenarioDaAplicacaoDoModeloDeFormulario.Modelo(PapelDoFormularioDeTeste.Inscricao,
            [item, CenarioDaAplicacaoDoModeloDeFormulario.Item("QUILOMBOLA", 2), CenarioDaAplicacaoDoModeloDeFormulario.Item("COR_RACA", 1, "ESCOLHA_UNICA")]);
        IReadOnlyList<DadoColetadoInput> itens = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(modelo.Conteudo.Itens!, [], modelo.Conteudo.Paginas!).Itens;
        itens.Single(i => i.DadoCodigo == "COR_RACA").Ordem.Should().BeLessThan(itens.Single(i => i.DadoCodigo == "CERTIFICADO").Ordem!.Value);
        itens.Single(i => i.DadoCodigo == "QUILOMBOLA").Ordem.Should().BeGreaterThan(itens.Single(i => i.DadoCodigo == "CERTIFICADO").Ordem!.Value);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code, e.Origem)).Should().Equal(
            ("modelo.itens[0].regras.obrigatoriedade.predicado[0][0].operador", "PredicadoDnf.OperadorIncompativelComDominio", "COR_RACA"),
            (null, GrafoFormularioErrorCodes.CitaDadoPosterior, "FLAG"));
    }
}
