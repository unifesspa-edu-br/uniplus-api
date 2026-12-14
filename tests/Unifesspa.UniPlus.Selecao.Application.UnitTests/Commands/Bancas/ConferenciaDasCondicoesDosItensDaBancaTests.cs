namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

public sealed class ConferenciaDasCondicoesDosItensDaBancaTests
{
    private static ContextoDoCatalogo Catalogo() => new(
        new Dictionary<string, Unifesspa.UniPlus.Configuracao.Contracts.DadoCandidatoView>(),
        new Dictionary<string, DadoDoCatalogo>(),
        new Dictionary<string, DescritorDadoCandidato>
        {
            ["PCD"] = DescritorDadoCandidato.Criar("PCD", TipoDominioDado.Booleano, null).Value!,
            ["COR"] = DescritorDadoCandidato.Criar("COR", TipoDominioDado.CategoricoEstatico, ["PRETA"]).Value!,
        }, new Dictionary<string, DominioDeValores>());

    private static CondicaoPrecondicaoInput Condicao(string dado, string operador, string valor) =>
        new(dado, operador, JsonDocument.Parse(valor).RootElement.Clone());

    private static ItemDeConferenciaInput Item(params CondicaoPrecondicaoInput[] condicoes) => new("item", "Texto", [condicoes]);

    [Fact]
    public void Conferir_AcumulaRecusasEConservaPosicoesDasCondicoes()
    {
        ItemDeConferenciaInput[] itens =
        [
            Item(Condicao("INEXISTENTE", "IGUAL", "true"), Condicao("PCD", "ALGUM_DE", "[\"SIM\"]")),
            Item(Condicao("COR", "IGUAL", "\"OUTRA\""), Condicao("PCD", "IGUAL", "true")),
        ];
        FieldError[] recusas = ConferenciaDasCondicoesDosItensDaBanca.Conferir(itens, "etapas[2].bancas[0]", Catalogo());
        recusas.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[2].bancas[0].itensDeConferencia[0].condicoes[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("etapas[2].bancas[0].itensDeConferencia[0].condicoes[0][1].operador", "PredicadoDnf.OperadorIncompativelComDominio"),
            ("etapas[2].bancas[0].itensDeConferencia[1].condicoes[0][0].valor", "PredicadoDnf.ValorForaDoDominio"));
    }

    [Fact]
    public void Conferir_FormaRecusada_NaoImpedeOutraCondicao()
    {
        ItemDeConferenciaInput item = Item(Condicao("PCD", "DESCONHECIDO", "true"), Condicao("AUSENTE", "IGUAL", "true"));
        FieldError recusa = ConferenciaDasCondicoesDosItensDaBanca.Conferir([item], "fases[0].bancasRequeridas[1]", Catalogo()).Should().ContainSingle().Which;
        recusa.Field.Should().Be("fases[0].bancasRequeridas[1].itensDeConferencia[0].condicoes[0][1].dado");
    }
    [Fact]
    public void Conferir_DadoIdentificavelComOperadorInvalido_RecusaDadoDesconhecido()
    {
        ItemDeConferenciaInput item = Item(Condicao("AUSENTE", "INVALIDO", "true"));
        FieldError recusa = ConferenciaDasCondicoesDosItensDaBanca.Conferir([item], "banca", Catalogo()).Should().ContainSingle().Which;
        recusa.Field.Should().Be("banca.itensDeConferencia[0].condicoes[0][0].dado");
        recusa.Error.Code.Should().Be("PredicadoDnf.DadoDesconhecido");
    }

    [Fact]
    public void Conferir_ValorMalformadoAindaConfereOperador()
    {
        ItemDeConferenciaInput item = Item(Condicao("PCD", "ALGUM_DE", "true"));
        FieldError recusa = ConferenciaDasCondicoesDosItensDaBanca.Conferir([item], "banca", Catalogo()).Should().ContainSingle().Which;
        recusa.Field.Should().Be("banca.itensDeConferencia[0].condicoes[0][0].operador");
        recusa.Error.Code.Should().Be("PredicadoDnf.OperadorIncompativelComDominio");
    }

}
