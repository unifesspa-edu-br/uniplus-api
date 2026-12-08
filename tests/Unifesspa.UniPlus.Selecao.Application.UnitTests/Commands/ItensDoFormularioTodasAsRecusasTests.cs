namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class ItensDoFormularioTodasAsRecusasTests
{
    [Fact]
    public void Resolver_RotuloVazioEValorForaDoDominio_DevolveAsDuasRecusas()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("")
            .ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]]).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([entrada], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
            ("itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void Resolver_CodigoVazioEOutroDesconhecido_ConfereExibicaoSemDuplicarCodigo()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput vazio = EntradaDoDadoColetadoDeTeste.Coletando("").ComRotulo("Campo")
            .ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]]).Construir();
        DadoColetadoInput desconhecido = EntradaDoDadoColetadoDeTeste.Coletando("abc", 1).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([vazio, desconhecido], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoCodigoObrigatorio),
            ("itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("itens[1].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    [Fact]
    public void ResolverGrupos_RotuloVazioEExibicaoForaDoDominio_DevolveAsDuasRecusas()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        GrupoColetadoInput grupo = Composicao() with
        {
            Rotulo = "",
            Regras = Composicao().Regras! with { Exibicao = [[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]] },
        };
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([grupo], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.ResolverGrupos(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].rotulo", GrupoFormularioErrorCodes.RotuloInvalido),
            ("grupos[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void ResolverGrupos_CampoComRotuloVazioEExibicaoInvalida_DevolveAsDuasRecusas()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput campo = EntradaDoDadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA")
            .ComRotulo("").DoTipo("ESCOLHA_UNICA").ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]]).Construir();
        GrupoColetadoInput grupo = Composicao() with { Subitens = [campo] };
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([grupo], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.ResolverGrupos(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].subitens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
            ("grupos[0].subitens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void Resolver_TipoDesconhecidoEExibicaoForaDoDominio_ConferePredicado()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Campo")
            .DoTipo("INVALIDO").ExibidoQuando([[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]]).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([entrada], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("itens[0].regras.exibicao[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

    [Fact]
    public void Resolver_ItemAceito_PreservaTodasAsRegras()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput entrada = EntradaCompleta();
        (List<DadoColetado> itens, List<FieldError> recusas, _) = EscritaDosItens.Resolver(
            LeituraDosItensDoFormulario.Ler([entrada], contexto), contexto);

        recusas.Should().BeEmpty();
        DadoColetado item = itens.Should().ContainSingle().Subject;
        item.Exibicao!.DadosCitados.Should().ContainSingle().Which.Should().Be("BAIXA_RENDA");
        item.Obrigatoriedade.Predicado!.DadosCitados.Should().ContainSingle().Which.Should().Be("BAIXA_RENDA");
        item.Restricoes.Should().ContainSingle();
        item.Impedimento!.Quando.DadosCitados.Should().ContainSingle().Which.Should().Be("COR_RACA");
    }

    [Fact]
    public async Task Handle_ExibicaoMalformadaEObrigatoriedadesCiclicas_PreservaCiclo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput primeiro = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").DoTipo("ESCOLHA_UNICA")
            .ExibidoQuando([[Condicao("BAIXA_RENDA", "INVALIDO", true)]])
            .ComObrigatoriedade("QUANDO", [[Condicao("BAIXA_RENDA", "IGUAL", true)]]).Construir();
        DadoColetadoInput segundo = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1)
            .ComObrigatoriedade("QUANDO", [[Condicao("COR_RACA", "IGUAL", "PRETA")]]).Construir();
        Result resultado = await DefinirNaHabilitacaoAsync(processo, [primeiro, segundo]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.obrigatoriedade.predicado[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior),
            (null, GrafoFormularioErrorCodes.GrafoComCiclo));
    }

    [Fact]
    public void Resolver_ExibicaoMalformadaEDadoDesconhecido_DevolveAmbasAsRecusas()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando("INEXISTENTE")
            .ExibidoQuando([[Condicao("BAIXA_RENDA", "INVALIDO", true)]]).Construir();
        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(LeituraDosItensDoFormulario.Ler([entrada], contexto), contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido));
    }

    private static DadoColetadoInput EntradaCompleta() => EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA")
        .DoTipo("ESCOLHA_UNICA").ExibidoQuando([[Condicao("BAIXA_RENDA", "IGUAL", true)]])
        .ComObrigatoriedade("QUANDO", [[Condicao("BAIXA_RENDA", "IGUAL", true)]])
        .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["PRETA"])]))
        .ComImpedimento(new ImpedimentoInput([[Condicao("COR_RACA", "IGUAL", "PRETA")]], "Não pode."))
        .Construir();

}
