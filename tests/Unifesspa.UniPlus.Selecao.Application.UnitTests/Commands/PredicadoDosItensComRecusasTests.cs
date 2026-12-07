namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PredicadoDosItensComRecusasTests
{
    [Fact]
    public void Resolver_CondicoesRecusadasEmClausulasDiferentes_DevolveTodasNasPosicoes()
    {
        ContextoDoCatalogo contexto = PredicadoComRecusasDeTeste.Contexto();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").DoTipo("ESCOLHA_UNICA")
            .ExibidoQuando(PredicadoComRecusasDeTeste.Condicoes()).Construir();

        (_, List<FieldError> recusas, _) = EscritaDosItens.Resolver(LeituraDosItensDoFormulario.Ler([item], contexto), contexto);

        recusas.Select(static e => (e.Field, e.Error.Code, e.Origem)).Should().Equal(
            ("itens[0].regras.exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_UM"),
            ("itens[0].regras.exibicao[1][1].dado", "PredicadoDnf.DadoDesconhecido", "DESCONHECIDO_DOIS"));
    }
}
