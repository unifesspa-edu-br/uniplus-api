namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListasVaziasNasOpcoesTests
{
    [Fact]
    public void SemanticaDasRestricoes_GruposComListasVazias_UsaAInformacaoDoContexto()
    {
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(ProcessoSeletivoConformeBuilder.Criar("PS Opções", out _), CatalogoDoConjuntoBasico.Dados);
        CondicaoDnf condicao = CondicaoDnf.Criar("SEXO", Operador.AlgumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        RegrasLidasDoCampo regras = new(null, null, [null], null) { GruposDasOpcoesRecusadas = [new(0, 0, predicado, [])] };
        Conferir(regras, contexto, ListasVaziasJaGravadas.Todas).Should().BeEmpty();
        Conferir(regras, contexto, ListasVaziasJaGravadas.Nenhuma).Select(static e => e.Field).Should().Equal(
            "restricoes[0].entradas[0].quando[0][0].valor", "restricoes[0].entradas[0].valores");
    }

    private static IEnumerable<FieldError> Conferir(RegrasLidasDoCampo regras, ContextoDoCatalogo contexto, ListasVaziasJaGravadas listas) =>
        ConferenciaNoCatalogo.SemanticaDasRestricoes(contexto.DadosDasRegras["COR_RACA"], TipoDeCampo.EscolhaUnica, regras,
            contexto.DadosDasRegras, contexto.Vocabulario, contexto.DominiosDinamicos, listas);
}
