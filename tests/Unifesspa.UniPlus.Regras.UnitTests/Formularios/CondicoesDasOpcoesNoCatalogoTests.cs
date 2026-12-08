namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class CondicoesDasOpcoesNoCatalogoTests
{
    [Fact]
    public void SemanticaDasRestricoes_DuasCondicoesDesconhecidas_RecusaCadaCondicaoNaOrdem()
    {
        DadoDoCatalogo alvo = Alvo();
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Condicao("DESCONHECIDO")), (1, Condicao("OUTRO"))]).Value!;
        OpcoesPermitidas opcoes = new([new(predicado, ["A"])]);
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal)
        { ["ALVO"] = DescritorDadoCandidato.Criar("ALVO", TipoDominioDado.CategoricoEstatico, ["A"]).Value! };

        IEnumerable<FieldError> recusas = ConferenciaNoCatalogo.SemanticaDasRestricoes(alvo, TipoDeCampo.EscolhaUnica, new RegrasLidasDoCampo(null, null, [opcoes], null),
            new Dictionary<string, DadoDoCatalogo>(), vocabulario, new Dictionary<string, DominioDeValores>());

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("restricoes[0].entradas[0].quando[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("restricoes[0].entradas[0].quando[1][0].dado", "PredicadoDnf.DadoDesconhecido"));
    }

    private static DadoDoCatalogo Alvo() => new("ALVO", "Alvo", TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico,
        OrigemDado.Declarado, "CAMPO_FORMULARIO:ALVO", FonteValoresDado.Catalogo, EscopoDado.Candidato,
        true, [new("A", "Opção A", true)], ProtecaoAprovada: true);

    private static CondicaoDnf Condicao(string dado) => CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
}
