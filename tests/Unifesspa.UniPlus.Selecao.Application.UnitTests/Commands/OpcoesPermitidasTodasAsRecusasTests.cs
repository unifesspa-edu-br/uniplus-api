namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class OpcoesPermitidasTodasAsRecusasTests
{
    [Fact]
    public void Resolver_ValoresAusentesEValoresForaDoDominio_DevolveTodasAsRecusas()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        RestricaoValorInput opcoes = new("OPCOES_PERMITIDAS", Entradas:
            [new(null!, [[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]]), new(["NAO_EXISTE"])]);
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").DoTipo("ESCOLHA_UNICA").ComRestricoes(opcoes).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([entrada], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.restricoes[0].entradas[0].valores", CodigosDeValidacao.Obrigatorio),
            ("itens[0].regras.restricoes[0]", ItemFormularioErrorCodes.RegraAutorreferente),
            ("itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("itens[0].regras.restricoes[0].entradas[1].valores", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }
    [Fact]
    public void Resolver_RotuloVazioEGruposRecusados_DevolveFormaESemantica()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        RestricaoValorInput opcoes = new("OPCOES_PERMITIDAS", Entradas: [null!, new(["NAO_EXISTE"])]);
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA")
            .ComRotulo("").DoTipo("ESCOLHA_UNICA").ComRestricoes(opcoes).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([entrada], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.restricoes[0].entradas[0]", RestricaoValorErrorCodes.OpcoesVazias),
            ("itens[0].apresentacao.rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
            ("itens[0].regras.restricoes[0].entradas[1].valores", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }

}
