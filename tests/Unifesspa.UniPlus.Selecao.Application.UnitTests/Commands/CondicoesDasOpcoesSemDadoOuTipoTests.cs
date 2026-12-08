namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class CondicoesDasOpcoesSemDadoOuTipoTests
{
    [Theory]
    [InlineData("BAIXA_RENDA", "INVALIDO", "itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido)]
    [InlineData("INEXISTENTE", "ESCOLHA_UNICA", "itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoDesconhecido)]
    public void Resolver_DadoOuTipoDesconhecido_ConfereCondicao(string dado, string tipo, string campo, string codigo)
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
        RestricaoValorInput opcoes = new("OPCOES_PERMITIDAS", Entradas:
            [new(["NAO_EXISTE"], [[Condicao("COR_RACA", "IGUAL", "NAO_EXISTE")]])]);
        DadoColetadoInput entrada = EntradaDoDadoColetadoDeTeste.Coletando(dado).DoTipo(tipo).ComRestricoes(opcoes).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([entrada], contexto);

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(lidos, contexto);

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (campo, codigo), ("itens[0].regras.restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }
}
