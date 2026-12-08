namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class ObrigatoriedadeComDuasCondicoesRecusadasTests
{
    private const string MensagemDaCondicao = "O operador da condição não é reconhecido. Os operadores aceitos são IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE.";

    private const string MensagemDoTipo = "A obrigatoriedade é SEMPRE ou NUNCA, sem predicado, ou QUANDO, com predicado.";

    private static readonly CondicaoPrecondicaoInput Condicao = new("COR", "INVALIDO", JsonSerializer.SerializeToElement(true));

    [Fact]
    public void Ler_ItemComDuasCondicoesETipoInvalidos_RecusaNaOrdem()
    {
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA")
            .ComObrigatoriedade("INVALIDO", [[Condicao, Condicao]]).Construir();
        ItensLidos lidos = LeituraDosItensDoFormulario.Ler([item], Contexto());

        lidos.Itens[0].Configuracao.Should().BeNull();
        lidos.Erros.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("itens[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.obrigatoriedade.predicado[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida"));
    }

    [Fact]
    public void Ler_GrupoComDuasCondicoesETipoInvalidos_RecusaNaOrdem()
    {
        GrupoColetadoInput grupo = Composicao() with
        {
            Regras = new(new ObrigatoriedadeInput("INVALIDO", [[Condicao, Condicao]]), null),
        };
        GruposLidos lidos = LeituraDosItensDoFormulario.LerGrupos([grupo], Contexto());

        lidos.Grupos[0].Configuracao.Should().BeNull();
        lidos.Erros.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("grupos[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("grupos[0].regras.obrigatoriedade.predicado[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("grupos[0].regras.obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida"));
    }

    [Fact]
    public void Ler_TermoComDuasCondicoesETipoInvalidos_RecusaNaOrdem()
    {
        TermoExigidoInput termo = EntradaDoTermoExigidoDeTeste.Exigindo("TERMO", 0)
            .ComObrigatoriedade("INVALIDO", [[Condicao, Condicao]]).Construir();
        TermosLidos lidos = EscritaDosTermos.Ler([termo]);

        lidos.Regras[0].Should().BeNull();
        lidos.Erros.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("termos[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("termos[0].regras.obrigatoriedade.predicado[0][1].operador", "CondicaoDnf.OperadorInvalido"),
            ("termos[0].regras.obrigatoriedade", "TermoExigidoFormulario.ObrigatoriedadeInvalida"));
    }

    [Theory]
    [InlineData("QUANDO", true, "itens[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido", MensagemDaCondicao)]
    [InlineData("INVALIDO", false, "itens[0].regras.obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida", MensagemDoTipo)]
    public void Ler_ItemComUmProblema_MantemRecusa(string tipo, bool condicaoInvalida, string campo, string codigo, string mensagem)
    {
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA")
            .ComObrigatoriedade(tipo, condicaoInvalida ? [[Condicao]] : null).Construir();

        LeituraDosItensDoFormulario.Ler([item], Contexto()).Erros.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal((campo, codigo, mensagem));
    }

    [Theory]
    [InlineData("QUANDO", true, "grupos[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido", MensagemDaCondicao)]
    [InlineData("INVALIDO", false, "grupos[0].regras.obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida", MensagemDoTipo)]
    public void Ler_GrupoComUmProblema_MantemRecusa(string tipo, bool condicaoInvalida, string campo, string codigo, string mensagem)
    {
        GrupoColetadoInput grupo = Composicao() with
        {
            Regras = new(new ObrigatoriedadeInput(tipo, condicaoInvalida ? [[Condicao]] : null), null),
        };

        LeituraDosItensDoFormulario.LerGrupos([grupo], Contexto()).Erros.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal((campo, codigo, mensagem));
    }

    [Theory]
    [InlineData("QUANDO", true, "termos[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido", MensagemDaCondicao)]
    [InlineData("INVALIDO", false, "termos[0].regras.obrigatoriedade", "TermoExigidoFormulario.ObrigatoriedadeInvalida", MensagemDoTipo)]
    public void Ler_TermoComUmProblema_MantemRecusa(string tipo, bool condicaoInvalida, string campo, string codigo, string mensagem)
    {
        TermoExigidoInput termo = EntradaDoTermoExigidoDeTeste.Exigindo("TERMO")
            .ComObrigatoriedade(tipo, condicaoInvalida ? [[Condicao]] : null).Construir();

        EscritaDosTermos.Ler([termo]).Erros.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal((campo, codigo, mensagem));
    }

    private static ContextoDoCatalogo Contexto() => ContextoDoCatalogo.De(ProcessoEmRascunho(), VocabularioSeed());
}
